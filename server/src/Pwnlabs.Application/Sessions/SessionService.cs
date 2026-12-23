using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Labs.Dtos;
using Pwnlabs.Application.Rooms;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Sessions;

public interface ISessionService
{
    Task<List<SessionSummary>> GetAllAsync(Guid teacherId);
    Task<SessionBoard> GetBoardAsync(Guid teacherId, Guid sessionId);
    Task<List<LogEntry>> GetLogAsync(Guid teacherId, Guid sessionId, Guid studentId);
    Task<ServerCheck> CheckServerAsync(Guid teacherId, Guid sessionId);
    Task<SessionSummary> CreateAsync(Guid teacherId, SessionRequest request);
    Task DeleteAsync(Guid teacherId, Guid sessionId);
    Task OpenAsync(Guid teacherId, Guid sessionId);
    Task PauseAsync(Guid teacherId, Guid sessionId);
    Task ResumeAsync(Guid teacherId, Guid sessionId);
    Task CloseAsync(Guid teacherId, Guid sessionId);
    Task ExtendAsync(Guid teacherId, Guid sessionId, ExtendRequest request);
    Task SendHintAsync(Guid teacherId, Guid sessionId, string text);

    Task<List<StudentSession>> GetForStudentAsync(Guid studentId);
    Task<StudentSession> GetForStudentAsync(Guid studentId, Guid sessionId);
    Task<StudentSessionRoom> GetRoomForStudentAsync(Guid studentId, Guid sessionId, string slug);

    /// <summary>Closes the sessions whose time is over. Called by the background worker.</summary>
    Task<int> CloseFinishedAsync();
}

public class SessionService(
    ISessionRepository sessions,
    IGroupRepository groups,
    IRoomRepository rooms,
    ILabRepository labRepository,
    ILabOrchestrator orchestrator,
    ILabService labs,
    IDesktopRepository desktopRepository,
    IDesktopService desktops,
    ISessionNotifier notifier,
    IOptions<SessionOptions> options,
    IOptions<LabOptions> labOptions,
    IOptions<DesktopOptions> desktopOptions) : ISessionService
{
    // ---------- Teacher ----------

    public async Task<List<SessionSummary>> GetAllAsync(Guid teacherId) =>
        (await sessions.GetByTeacherAsync(teacherId)).Select(ToSummary).ToList();

    public async Task<SessionSummary> CreateAsync(Guid teacherId, SessionRequest request)
    {
        var group = await groups.GetAsync(teacherId, request.GroupId) ?? throw new NotFoundException("Group not found.");

        if (request.DurationMinutes > options.Value.MaxDurationMinutes)
        {
            throw new ConflictException($"A session can last at most {options.Value.MaxDurationMinutes} minutes.");
        }

        var session = new Session
        {
            GroupId = group.Id,
            Name = request.Name.Trim(),
            DurationMinutes = request.DurationMinutes,
            IsExam = request.IsExam,
            HasDesktop = request.HasDesktop
        };

        if (request.HasDesktop && desktopOptions.Value.Max == 0) throw new ConflictException("This server has no Kali desktops (Desktops:Max is 0).");

        foreach (var slug in request.Rooms.Distinct())
        {
            var room = await rooms.GetPublishedBySlugAsync(slug, teacherId) ?? throw new NotFoundException($"Room '{slug}' not found.");
            if (room.OwnerId is not null && room.Verification == RoomVerification.NotTested)
            {
                throw new ConflictException($"{room.Title} was not tested yet. Solve it once, then use it in a session.");
            }

            session.Rooms.Add(new SessionRoom { SessionId = session.Id, RoomId = room.Id, Order = session.Rooms.Count });
        }

        sessions.Add(session);
        await sessions.SaveChangesAsync();
        session.Group = group;
        return ToSummary(session);
    }

    public async Task DeleteAsync(Guid teacherId, Guid sessionId)
    {
        var session = await FindAsync(teacherId, sessionId);
        await StopLabsAsync(session);
        sessions.Remove(session);
        await sessions.SaveChangesAsync();
        await notifier.ChangedAsync(session);
    }

    public Task OpenAsync(Guid teacherId, Guid sessionId) => ChangeAsync(teacherId, sessionId, session =>
    {
        Require(session, SessionStatus.Draft);
        session.Status = SessionStatus.Open;
        session.OpenedAt = DateTime.UtcNow;
        session.EndsAt = session.OpenedAt.Value.AddMinutes(session.DurationMinutes);
        return Task.CompletedTask;
    });

    public Task PauseAsync(Guid teacherId, Guid sessionId) => ChangeAsync(teacherId, sessionId, session =>
    {
        Require(session, SessionStatus.Open);
        session.Status = SessionStatus.Paused;
        session.PausedAt = DateTime.UtcNow;
        return Task.CompletedTask;
    });

    // The pause is given back: the session and the running labs end later by as much as it lasted.
    public Task ResumeAsync(Guid teacherId, Guid sessionId) => ChangeAsync(teacherId, sessionId, async session =>
    {
        Require(session, SessionStatus.Paused);
        var paused = DateTime.UtcNow - session.PausedAt!.Value;
        session.Status = SessionStatus.Open;
        session.PausedAt = null;
        session.EndsAt += paused;

        foreach (var lab in await sessions.GetRunningLabsAsync(session.Id)) lab.ExpiresAt += paused;
    });

    public Task CloseAsync(Guid teacherId, Guid sessionId) => ChangeAsync(teacherId, sessionId, async session =>
    {
        if (session.Status is not (SessionStatus.Open or SessionStatus.Paused)) Require(session, SessionStatus.Open);
        await EndAsync(session);
    });

    public Task ExtendAsync(Guid teacherId, Guid sessionId, ExtendRequest request) =>
        ChangeAsync(teacherId, sessionId, async session =>
        {
            if (session.Status is not (SessionStatus.Open or SessionStatus.Paused)) Require(session, SessionStatus.Open);

            var before = session.Group!.Students.ToDictionary(s => s.Id, s => SessionRules.EndFor(session, s.Id));

            if (request.StudentId is null)
            {
                session.EndsAt = session.EndsAt!.Value.AddMinutes(request.Minutes);
            }
            else
            {
                if (!before.ContainsKey(request.StudentId.Value)) throw new NotFoundException("Student not found.");
                var extension = session.Extensions.FirstOrDefault(e => e.StudentId == request.StudentId);
                if (extension is null)
                {
                    extension = new SessionExtension { SessionId = session.Id, StudentId = request.StudentId.Value };
                    session.Extensions.Add(extension);
                }

                extension.Minutes += request.Minutes;
            }

            // A lab that was cut to the end of the session gets the extra time too.
            foreach (var lab in await sessions.GetRunningLabsAsync(session.Id))
            {
                if (before.GetValueOrDefault(lab.UserId) is { } oldEnd && lab.ExpiresAt >= oldEnd)
                {
                    lab.ExpiresAt = LabEnd(session, lab.UserId, lab.CreatedAt);
                }
            }
        });

    public Task SendHintAsync(Guid teacherId, Guid sessionId, string text) => ChangeAsync(teacherId, sessionId, session =>
    {
        session.Hints.Add(new SessionHint { SessionId = session.Id, Text = text.Trim() });
        return Task.CompletedTask;
    });

    public async Task<SessionBoard> GetBoardAsync(Guid teacherId, Guid sessionId)
    {
        var session = await FindAsync(teacherId, sessionId);
        var running = await sessions.GetRunningLabsAsync(session.Id);
        var events = (await sessions.GetEventsAsync(session.Id)).ToLookup(e => e.StudentId);
        var withScreen = (await desktopRepository.GetAllAsync(session.Id)).Where(d => d.ScreenPort != 0).Select(d => d.UserId).ToHashSet();
        var idleSince = DateTime.UtcNow.AddMinutes(-options.Value.IdleMinutes);

        var states = session.Group!.Students.Select(student =>
        {
            var own = events[student.Id].ToList();
            var last = own.LastOrDefault()?.At;
            return new StudentState(
                student.Id,
                running.FirstOrDefault(l => l.UserId == student.Id)?.Room?.Title,
                last,
                session.Status == SessionStatus.Open && (last ?? session.OpenedAt) < idleSince,
                own.Count(e => e.Type == SessionEventType.WrongFlag),
                own.Where(e => e.Type == SessionEventType.ForeignFlag).Select(e => e.Detail!).Distinct().ToList(),
                session.Extensions.FirstOrDefault(e => e.StudentId == student.Id)?.Minutes ?? 0,
                withScreen.Contains(student.Id));
        }).ToList();

        return new SessionBoard(ToSummary(session), session.PausedAt, BoardRooms(session),
            await RowsAsync(session), states, Hints(session));
    }

    public async Task<List<LogEntry>> GetLogAsync(Guid teacherId, Guid sessionId, Guid studentId)
    {
        var session = await FindAsync(teacherId, sessionId);
        return (await sessions.GetEventsAsync(session.Id, studentId))
            .Select(e => new LogEntry(e.At, e.Type.ToString(), e.Room?.Title, e.Detail)).ToList();
    }

    public async Task<ServerCheck> CheckServerAsync(Guid teacherId, Guid sessionId)
    {
        var session = await FindAsync(teacherId, sessionId);
        var limits = labOptions.Value;
        var students = session.Group!.Students.Count;
        var sessionRooms = session.Rooms.Select(r => r.Room!).ToList();

        var missing = new List<string>();
        foreach (var room in sessionRooms)
        {
            foreach (var image in room.Companions.Select(c => c.Image).Append(room.Image).Append(limits.GatewayImage))
            {
                if (await orchestrator.ImageExistsAsync(image)) continue;
                missing.Add(room.Title);
                break;
            }
        }

        // The worst case: every student at once in the room with the most containers.
        var containers = sessionRooms.Select(r => r.Companions.Count + 1).DefaultIfEmpty(1).Max();
        var memory = (long)students * limits.MaxActiveLabsPerUser * containers * limits.MemoryLimitMb;

        int? desktopLimit = null;
        if (session.HasDesktop)
        {
            desktopLimit = desktopOptions.Value.Max;
            memory += (long)Math.Min(students, desktopOptions.Value.Max) * desktopOptions.Value.MemoryMb;
            if (!await orchestrator.ImageExistsAsync(desktopOptions.Value.Image)) missing.Add("Kali desktop");
        }

        return new ServerCheck(students, limits.MaxActiveLabsServer, await labRepository.CountAllRunningAsync(),
            memory, await orchestrator.GetTotalMemoryMbAsync(), missing, desktopLimit);
    }

    public async Task<int> CloseFinishedAsync()
    {
        var finished = (await sessions.GetOpenAsync()).Where(s => SessionRules.LastEnd(s) <= DateTime.UtcNow).ToList();
        foreach (var session in finished)
        {
            await EndAsync(session);
            await sessions.SaveChangesAsync();
            await notifier.ChangedAsync(session);
        }

        return finished.Count;
    }

    // ---------- Student ----------

    public async Task<List<StudentSession>> GetForStudentAsync(Guid studentId)
    {
        var result = new List<StudentSession>();
        foreach (var session in await sessions.GetForStudentAsync(studentId))
        {
            result.Add(await ToStudentSessionAsync(session, studentId, withLeaderboard: false));
        }

        return result;
    }

    public async Task<StudentSession> GetForStudentAsync(Guid studentId, Guid sessionId) =>
        await ToStudentSessionAsync(await FindForStudentAsync(studentId, sessionId), studentId, withLeaderboard: true);

    public async Task<StudentSessionRoom> GetRoomForStudentAsync(Guid studentId, Guid sessionId, string slug)
    {
        var session = await FindForStudentAsync(studentId, sessionId);
        var room = session.Rooms.Select(r => r.Room!).FirstOrDefault(r => r.Slug == slug) ?? throw new NotFoundException("Room not found.");
        var found = (await sessions.GetCapturesAsync(session.Id)).Where(c => c.UserId == studentId).Select(c => c.RoomFlagId).ToHashSet();

        var response = RoomService.ToResponse(room);
        if (session.IsExam)
        {
            response = response with { Flags = response.Flags.Select(f => f with { Hint = "" }).ToList() };
        }

        var foundKeys = room.Flags.OrderBy(f => f.Order).Where(f => found.Contains(f.Id)).Select(f => f.Key).ToList();
        return new StudentSessionRoom(session.Id, session.Name, session.Status.ToString(), session.HasDesktop, response, new RoomProgressResponse
        {
            FoundFlags = foundKeys,
            TotalFlags = room.Flags.Count,
            Completed = foundKeys.Count == room.Flags.Count
        });
    }

    private async Task<StudentSession> ToStudentSessionAsync(Session session, Guid studentId, bool withLeaderboard)
    {
        var rows = await RowsAsync(session);
        var own = rows.First(r => r.StudentId == studentId);

        var studentRooms = Ordered(session).Select((room, i) => new StudentRoom(room.Slug, room.Title, room.Category.ToString(),
            room.Difficulty.ToString(), room.Points, own.Found[i], room.Flags.Count, room.NeedsKali)).ToList();

        return new StudentSession(session.Id, session.Name, session.Status.ToString(), session.IsExam, session.HasDesktop,
            SessionRules.EndFor(session, studentId), session.PausedAt, studentRooms, Hints(session),
            withLeaderboard && !session.IsExam ? rows : null);
    }

    // ---------- Shared ----------

    /// <summary>When a lab started at this moment has to stop: its own lifetime or the student's end, whichever is first.</summary>
    private DateTime LabEnd(Session session, Guid studentId, DateTime startedAt)
    {
        var lifetime = startedAt.AddMinutes(labOptions.Value.LifetimeMinutes);
        var end = SessionRules.EndFor(session, studentId);
        return end < lifetime ? end.Value : lifetime;
    }

    private async Task EndAsync(Session session)
    {
        await StopLabsAsync(session);
        session.Status = SessionStatus.Closed;
        session.PausedAt = null;
        session.ClosedAt = DateTime.UtcNow;
    }

    private async Task StopLabsAsync(Session session)
    {
        await labs.StopManyAsync(await sessions.GetRunningLabsAsync(session.Id));
        await desktops.StopSessionAsync(session.Id);
    }

    private async Task ChangeAsync(Guid teacherId, Guid sessionId, Func<Session, Task> change)
    {
        var session = await FindAsync(teacherId, sessionId);
        await change(session);
        await sessions.SaveChangesAsync();
        await notifier.ChangedAsync(session);
    }

    private static void Require(Session session, SessionStatus status)
    {
        if (session.Status == status) return;
        throw new ConflictException(session.Status switch
        {
            SessionStatus.Draft => "The session is not open yet.",
            SessionStatus.Open => "The session is already open.",
            SessionStatus.Paused => "The session is paused.",
            _ => "The session is over."
        });
    }

    // A room gives its points in proportion to the flags found. With equal points, who got there first is ahead.
    private async Task<List<BoardRow>> RowsAsync(Session session)
    {
        var captures = (await sessions.GetCapturesAsync(session.Id)).ToLookup(c => c.UserId);
        var ordered = Ordered(session);

        return session.Group!.Students.Select(student =>
        {
            var own = captures[student.Id].Select(c => c.RoomFlagId).ToHashSet();
            var found = ordered.Select(room => room.Flags.Count(f => own.Contains(f.Id))).ToList();
            var points = ordered.Select((room, i) => room.Flags.Count == 0 ? 0 : room.Points * found[i] / room.Flags.Count).Sum();
            var last = captures[student.Id].Select(c => c.CapturedAt).DefaultIfEmpty(DateTime.MaxValue).Max();
            return (Row: new BoardRow(student.Id, student.FullName ?? student.Username, points, found), Last: last);
        }).OrderByDescending(x => x.Row.Points).ThenBy(x => x.Last).ThenBy(x => x.Row.Name).Select(x => x.Row).ToList();
    }

    private static List<Room> Ordered(Session session) => session.Rooms.OrderBy(r => r.Order).Select(r => r.Room!).ToList();

    private static List<BoardRoom> BoardRooms(Session session) =>
        Ordered(session).Select(r => new BoardRoom(r.Slug, r.Title, r.Points, r.Flags.Count)).ToList();

    private static List<HintResponse> Hints(Session session) =>
        session.Hints.OrderByDescending(h => h.SentAt).Select(h => new HintResponse(h.Text, h.SentAt)).ToList();

    private async Task<Session> FindAsync(Guid teacherId, Guid sessionId) =>
        await sessions.GetAsync(teacherId, sessionId) ?? throw new NotFoundException("Session not found.");

    private async Task<Session> FindForStudentAsync(Guid studentId, Guid sessionId) =>
        await sessions.GetForStudentAsync(studentId, sessionId) ?? throw new NotFoundException("Session not found.");

    private static SessionSummary ToSummary(Session s) => new(s.Id, s.Name, s.GroupId, s.Group?.Name ?? "", s.Status.ToString(),
        s.IsExam, s.DurationMinutes, s.Rooms.Count, s.CreatedAt, s.OpenedAt, s.EndsAt);
}
