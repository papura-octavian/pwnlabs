using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Auth;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Labs.Dtos;
using Pwnlabs.Application.Rooms;
using Pwnlabs.Application.Server;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Sessions;

public interface ISessionService
{
    Task<List<SessionSummary>> GetAllAsync(Guid teacherId);
    Task<SessionBoard> GetBoardAsync(Guid teacherId, Guid sessionId);
    Task<List<LogEntry>> GetLogAsync(Guid teacherId, Guid sessionId, Guid studentId);
    Task<SessionSummary> CreateAsync(Guid teacherId, SessionRequest request);
    Task DeleteAsync(Guid teacherId, Guid sessionId);
    /// <summary>Kali in the browser, on or off. Only before the session opens.</summary>
    Task SetDesktopAsync(Guid teacherId, Guid sessionId, bool on);
    /// <summary>The most AI answers one student gets in this session, also while it runs.</summary>
    Task SetAiAnswersAsync(Guid teacherId, Guid sessionId, int answersEach);
    Task OpenAsync(Guid teacherId, Guid sessionId);
    Task PauseAsync(Guid teacherId, Guid sessionId);
    Task ResumeAsync(Guid teacherId, Guid sessionId);
    Task CloseAsync(Guid teacherId, Guid sessionId);
    Task ExtendAsync(Guid teacherId, Guid sessionId, ExtendRequest request);
    /// <summary>More time for one running lab, or for all that are not solved. Any number of times.</summary>
    Task ExtendLabsAsync(Guid teacherId, Guid sessionId, Guid? labId);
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
    ILabService labs,
    IDesktopRepository desktopRepository,
    IDesktopService desktops,
    ISessionNotifier notifier,
    IServerCapacity capacity,
    IOptions<SessionOptions> options,
    IOptions<LabOptions> labOptions,
    IRefreshTokenRepository refreshTokens,
    IOptions<SignInOptions> signIn,
    IAiRepository aiKeys) : ISessionService
{
    // ---------- Teacher ----------

    public async Task<List<SessionSummary>> GetAllAsync(Guid teacherId)
    {
        var solves = (await sessions.CountSolvesAsync(teacherId)).ToDictionary(s => (s.SessionId, s.RoomId), s => s.Students);
        return (await sessions.GetByTeacherAsync(teacherId))
            .Select(s => ToSummary(s, s.Rooms.OrderBy(r => r.Order).Select(r => solves.GetValueOrDefault((s.Id, r.RoomId))).ToList()))
            .ToList();
    }

    public async Task<SessionSummary> CreateAsync(Guid teacherId, SessionRequest request)
    {
        var group = await groups.GetAsync(teacherId, request.GroupId) ?? throw new NotFoundException("Group not found.");

        if (options.Value.MaxDurationMinutes is > 0 and var longest && request.DurationMinutes > longest)
        {
            throw new ConflictException($"A session can last at most {longest} minutes.");
        }

        var session = new Session
        {
            GroupId = group.Id,
            Name = request.Name.Trim(),
            DurationMinutes = request.DurationMinutes,
            IsExam = request.IsExam,
            HasDesktop = request.HasDesktop
        };

        if (request.HasDesktop) await RequireDesktopsAsync();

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
        return ToSummary(session, session.Rooms.Select(_ => 0).ToList());
    }

    public async Task DeleteAsync(Guid teacherId, Guid sessionId)
    {
        var session = await FindAsync(teacherId, sessionId);
        await StopLabsAsync(session);
        sessions.Remove(session);
        await sessions.SaveChangesAsync();
        await notifier.ChangedAsync(session);
    }

    public async Task SetDesktopAsync(Guid teacherId, Guid sessionId, bool on)
    {
        if (on) await RequireDesktopsAsync();
        await ChangeAsync(teacherId, sessionId, session =>
        {
            Require(session, SessionStatus.Draft);
            session.HasDesktop = on;
            return Task.CompletedTask;
        });
    }

    public Task SetAiAnswersAsync(Guid teacherId, Guid sessionId, int answersEach) => ChangeAsync(teacherId, sessionId, session =>
    {
        if (session.Status == SessionStatus.Closed) throw new ConflictException("The session is over.");
        session.AiAnswersEach = answersEach;
        return Task.CompletedTask;
    });

    public Task OpenAsync(Guid teacherId, Guid sessionId) => ChangeAsync(teacherId, sessionId, async session =>
    {
        Require(session, SessionStatus.Draft);
        session.Status = SessionStatus.Open;
        session.OpenedAt = DateTime.UtcNow;
        session.EndsAt = session.OpenedAt.Value.AddMinutes(session.DurationMinutes);

        // Two devices signed in before the exam would otherwise both stay in it, and nobody would know.
        if (session.IsExam)
        {
            await refreshTokens.KeepNewestAsync(session.Group!.Students.Select(s => s.Id).ToList(),
                TimeSpan.FromSeconds(signIn.Value.SharedCookieSeconds));
        }
    });

    public async Task PauseAsync(Guid teacherId, Guid sessionId)
    {
        await ChangeAsync(teacherId, sessionId, session =>
        {
            Require(session, SessionStatus.Open);
            session.Status = SessionStatus.Paused;
            session.PausedAt = DateTime.UtcNow;
            return Task.CompletedTask;
        });
        await TellDuelsAsync(sessionId, _ => "pause");
    }

    // The pause is given back: the session and the running labs end later by as much as it lasted.
    public async Task ResumeAsync(Guid teacherId, Guid sessionId)
    {
        await ChangeAsync(teacherId, sessionId, async session =>
        {
            Require(session, SessionStatus.Paused);
            var paused = DateTime.UtcNow - session.PausedAt!.Value;
            session.Status = SessionStatus.Open;
            session.PausedAt = null;
            session.EndsAt += paused;

            foreach (var lab in await sessions.GetRunningLabsAsync(session.Id))
            {
                lab.ExpiresAt += paused;
                lab.LifetimeEndsAt += paused;
            }
        });
        await TellDuelsAsync(sessionId, _ => "resume");
    }

    public Task CloseAsync(Guid teacherId, Guid sessionId) => ChangeAsync(teacherId, sessionId, async session =>
    {
        if (session.Status is not (SessionStatus.Open or SessionStatus.Paused)) Require(session, SessionStatus.Open);
        await EndAsync(session);
    });

    public async Task ExtendAsync(Guid teacherId, Guid sessionId, ExtendRequest request)
    {
        Dictionary<Guid, DateTime?> before = [];
        var session = await ChangeAsync(teacherId, sessionId, async session =>
        {
            if (session.Status is not (SessionStatus.Open or SessionStatus.Paused)) Require(session, SessionStatus.Open);

            before = session.Group!.Students.ToDictionary(s => s.Id, s => SessionRules.EndFor(session, s.Id));
            var now = session.PausedAt ?? DateTime.UtcNow;

            // Taking away more than what is left would close the session by surprise; Close session is for that.
            void RequireTimeLeft(DateTime? end)
            {
                if (request.Minutes < 0 && end <= now) throw new ConflictException("There is not that much time left.");
            }

            if (request.StudentId is null)
            {
                session.EndsAt = session.EndsAt!.Value.AddMinutes(request.Minutes);
                RequireTimeLeft(session.EndsAt);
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
                RequireTimeLeft(SessionRules.EndFor(session, request.StudentId.Value));
            }

            // A lab that was cut to the end of the session gets the extra time too, and none outlives a nearer end.
            foreach (var lab in await sessions.GetRunningLabsAsync(session.Id))
            {
                if (before.GetValueOrDefault(lab.UserId) is not { } oldEnd) continue;
                var end = LabTime.FullEnd(lab, SessionRules.EndFor(session, lab.UserId));
                if (lab.ExpiresAt >= oldEnd || lab.ExpiresAt > end) lab.ExpiresAt = end;
            }
        });

        // The players of a duel share one clock, so it follows the one whose time is over first.
        await TellDuelsAsync(sessionId, duel =>
        {
            var added = duel.Min(l => SessionRules.EndFor(session, l.UserId)) - duel.Min(l => before.GetValueOrDefault(l.UserId));
            var labLeft = duel.Min(l => l.ExpiresAt) - (session.PausedAt ?? DateTime.UtcNow);
            return added is { } change && change != TimeSpan.Zero && labLeft > TimeSpan.Zero
                ? $"add {(int)change.TotalSeconds} {(int)labLeft.TotalSeconds}"
                : null;
        });
    }

    public async Task ExtendLabsAsync(Guid teacherId, Guid sessionId, Guid? labId)
    {
        var minutes = labOptions.Value.ExtendMinutes;
        if (minutes <= 0) throw new ConflictException("This server does not add time to labs.");

        Dictionary<string, DateTime> before = [];
        var session = await ChangeAsync(teacherId, sessionId, async session =>
        {
            if (session.Status is not (SessionStatus.Open or SessionStatus.Paused)) Require(session, SessionStatus.Open);

            var running = await sessions.GetRunningLabsAsync(session.Id);
            DateTime? EndOf(LabInstance lab) => SessionRules.EndFor(session, lab.UserId);
            List<LabInstance> chosen;
            if (labId is null)
            {
                chosen = running.Where(l => !LabTime.StopsEarly(l, EndOf(l))).ToList();
                if (chosen.Count == 0) throw new ConflictException("No lab needs more time now.");
            }
            else
            {
                var one = running.FirstOrDefault(l => l.Id == labId) ?? throw new NotFoundException("This lab does not run any more.");
                // The players of a duel share their containers, so they get the time together.
                chosen = running.Where(l => l.ContainerId == one.ContainerId).ToList();
            }

            before = running.GroupBy(l => l.ContainerId).ToDictionary(duel => duel.Key, duel => duel.Min(l => l.ExpiresAt));
            var longer = chosen.Where(l => LabTime.MinutesToGet(l, EndOf(l), minutes) > 0).ToList();
            if (longer.Count == 0) throw new ConflictException("Labs stop when the session ends. Change the time of the session to give more.");
            foreach (var lab in longer) LabTime.Add(lab, EndOf(lab), minutes);
        });

        var now = session.PausedAt ?? DateTime.UtcNow;
        await TellDuelsAsync(sessionId, duel =>
        {
            var end = duel.Min(l => l.ExpiresAt);
            var added = end - before.GetValueOrDefault(duel[0].ContainerId, end);
            return added > TimeSpan.Zero ? $"add {(int)added.TotalSeconds} {(int)(end - now).TotalSeconds}" : null;
        });
    }

    public async Task SendHintAsync(Guid teacherId, Guid sessionId, string text)
    {
        var hint = new SessionHint { SessionId = sessionId, Text = text.Trim() };
        var session = await ChangeAsync(teacherId, sessionId, session =>
        {
            session.Hints.Add(hint);
            return Task.CompletedTask;
        });

        // Before and after the session the message only waits on its page.
        if (session.Status is SessionStatus.Open or SessionStatus.Paused)
        {
            await notifier.MessageAsync(session, hint);
        }
    }

    public async Task<SessionBoard> GetBoardAsync(Guid teacherId, Guid sessionId)
    {
        var session = await FindAsync(teacherId, sessionId);
        var running = await sessions.GetRunningLabsAsync(session.Id);
        var events = (await sessions.GetEventsAsync(session.Id)).ToLookup(e => e.StudentId);
        var captures = (await sessions.GetCapturesAsync(session.Id)).ToLookup(c => c.UserId);
        var ordered = Ordered(session);
        var withScreen = (await desktopRepository.GetAllAsync(session.Id)).Where(d => d.ScreenPort != 0).Select(d => d.UserId).ToHashSet();
        var idleSince = DateTime.UtcNow.AddMinutes(-options.Value.IdleMinutes);

        var states = session.Group!.Students.Select(student =>
        {
            var own = events[student.Id].ToList();
            var last = own.LastOrDefault()?.At;
            var lab = running.FirstOrDefault(l => l.UserId == student.Id);
            var found = FoundFlags(ordered, captures[student.Id]);
            var solved = ordered.FindIndex(r => r.Id == lab?.RoomId) is >= 0 and var room
                && found.Count(f => f.Room == room) == ordered[room].Flags.Count;
            return new StudentState(
                student.Id,
                lab?.Room?.Title,
                last,
                session.Status == SessionStatus.Open && (last ?? session.OpenedAt) < idleSince,
                own.Count(e => e.Type == SessionEventType.WrongFlag),
                own.Where(e => e.Type == SessionEventType.ForeignFlag).Select(e => e.Detail!).Distinct().ToList(),
                session.Extensions.FirstOrDefault(e => e.StudentId == student.Id)?.Minutes ?? 0,
                own.FirstOrDefault(e => e.Type == SessionEventType.LabStarted)?.At,
                found,
                solved ? lab!.ExpiresAt : null,
                withScreen.Contains(student.Id),
                Visits(ordered, own, running.Where(l => l.UserId == student.Id).Select(l => l.RoomId).ToHashSet()),
                own.Where(e => e.Type == SessionEventType.OtherDevice).Select(e => e.At).ToList(),
                running.Where(l => l.UserId == student.Id).OrderBy(l => l.ExpiresAt).Select(l => ToRunningLab(session, l, ordered)).ToList());
        }).ToList();
        var rows = Rows(session, captures);
        var solvedBy = ordered.Select((room, i) => rows.Count(row => room.Flags.Count > 0 && row.Found[i] == room.Flags.Count)).ToList();

        return new SessionBoard(ToSummary(session, solvedBy), session.PausedAt, session.ClosedAt, BoardRooms(session),
            rows, states, Hints(session), labOptions.Value.ExtendMinutes);
    }

    private RunningLab ToRunningLab(Session session, LabInstance lab, List<Room> ordered)
    {
        var end = SessionRules.EndFor(session, lab.UserId);
        return new RunningLab(lab.Id, ordered.FindIndex(r => r.Id == lab.RoomId), lab.ExpiresAt,
            LabTime.MinutesToGet(lab, end, labOptions.Value.ExtendMinutes), LabTime.StopsEarly(lab, end));
    }

    public async Task<List<LogEntry>> GetLogAsync(Guid teacherId, Guid sessionId, Guid studentId)
    {
        var session = await FindAsync(teacherId, sessionId);
        return (await sessions.GetEventsAsync(session.Id, studentId))
            .Select(e => new LogEntry(e.At, e.Type.ToString(), e.Room?.Title, e.Detail)).ToList();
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
        var tried = (await sessions.GetTriedRoomsAsync(studentId)).ToHashSet();
        foreach (var session in await sessions.GetForStudentAsync(studentId))
        {
            result.Add(await ToStudentSessionAsync(session, studentId, tried, withLeaderboard: false));
        }

        return result;
    }

    public async Task<StudentSession> GetForStudentAsync(Guid studentId, Guid sessionId) =>
        await ToStudentSessionAsync(await FindForStudentAsync(studentId, sessionId), studentId,
            (await sessions.GetTriedRoomsAsync(studentId)).ToHashSet(), withLeaderboard: true);

    public async Task<StudentSessionRoom> GetRoomForStudentAsync(Guid studentId, Guid sessionId, string slug)
    {
        var session = await FindForStudentAsync(studentId, sessionId);
        var room = session.Rooms.Select(r => r.Room!).FirstOrDefault(r => r.Slug == slug) ?? throw new NotFoundException("Room not found.");
        var found = (await sessions.GetCapturesAsync(session.Id)).Where(c => c.UserId == studentId).Select(c => c.RoomFlagId).ToHashSet();

        // The topic names the weakness, so it is for teachers only.
        var response = RoomService.ToResponse(room) with { Topic = null };
        if (session.IsExam)
        {
            response = response with { Flags = response.Flags.Select(f => f with { Hint = "" }).ToList() };
        }

        var foundKeys = room.Flags.OrderBy(f => f.Order).Where(f => found.Contains(f.Id)).Select(f => f.Key).ToList();
        // Even the key of a flag can give its weakness away, so the others stay on the server.
        if (room.HiddenFlags) response = response with { Flags = response.Flags.Where(f => foundKeys.Contains(f.Key)).ToList() };

        return new StudentSessionRoom(session.Id, session.Name, session.Status.ToString(), session.HasDesktop, response, new RoomProgressResponse
        {
            FoundFlags = foundKeys,
            TotalFlags = room.Flags.Count,
            Completed = foundKeys.Count == room.Flags.Count
        }, await GetAiAnswersAsync(session, room, studentId));
    }

    private async Task<AiAnswers?> GetAiAnswersAsync(Session session, Room room, Guid studentId)
    {
        var teacherId = session.Group!.TeacherId;
        if (!room.UsesAi || session.Status == SessionStatus.Closed || await rooms.GetChosenModelAsync(teacherId, room) is not { WithKey: true }) return null;
        return await aiKeys.GetKeyAsync(teacherId) is not { } key ? null
            : new AiAnswers(await aiKeys.CountAsync(session.Id, studentId), session.AiAnswersEach ?? key.AnswersEach);
    }

    private async Task<StudentSession> ToStudentSessionAsync(Session session, Guid studentId, HashSet<TriedRoom> tried, bool withLeaderboard)
    {
        var rows = await RowsAsync(session);
        var own = rows.First(r => r.StudentId == studentId);

        var studentRooms = Ordered(session).Select((room, i) => new StudentRoom(room.Slug, room.Title, room.Category.ToString(),
            room.Difficulty.ToString(), room.Points, own.Found[i], room.Flags.Count, room.NeedsKali,
            tried.Contains(new TriedRoom(session.Id, room.Id)))).ToList();

        return new StudentSession(session.Id, session.Name, session.Status.ToString(), session.IsExam, session.HasDesktop,
            SessionRules.EndFor(session, studentId), session.PausedAt, session.ClosedAt, studentRooms, Hints(session),
            withLeaderboard && !session.IsExam ? rows : null);
    }

    // ---------- Shared ----------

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

    /// <summary>A duel keeps its own clock, so it has to hear about a change. Null: nothing to say to this one.</summary>
    private async Task TellDuelsAsync(Guid sessionId, Func<List<LabInstance>, string?> lineFor)
    {
        var lines = (await sessions.GetRunningLabsAsync(sessionId))
            .Where(l => l.Room is { Players: > 1 })
            .GroupBy(l => l.ContainerId)
            .Select(duel => (ContainerId: duel.Key, Line: lineFor(duel.ToList())))
            .Where(d => d.Line is not null)
            .ToDictionary(d => d.ContainerId, d => d.Line!);

        if (lines.Count > 0) await labs.TellRoomsAsync(lines);
    }

    private async Task<Session> ChangeAsync(Guid teacherId, Guid sessionId, Func<Session, Task> change)
    {
        var session = await FindAsync(teacherId, sessionId);
        await change(session);
        await sessions.SaveChangesAsync();
        await notifier.ChangedAsync(session);
        return session;
    }

    private async Task RequireDesktopsAsync()
    {
        if ((await capacity.GetLimitsAsync()).DesktopLimit == 0) throw new ConflictException("This server has no Kali desktops.");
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
    private async Task<List<BoardRow>> RowsAsync(Session session) =>
        Rows(session, (await sessions.GetCapturesAsync(session.Id)).ToLookup(c => c.UserId));

    private static List<BoardRow> Rows(Session session, ILookup<Guid, FlagCapture> captures)
    {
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

    private static List<FoundFlag> FoundFlags(List<Room> ordered, IEnumerable<FlagCapture> captures)
    {
        var places = ordered.SelectMany((room, r) => FlagsOf(room).Select((flag, f) => (flag.Id, Room: r, Flag: f)))
            .ToDictionary(x => x.Id);
        return captures.Where(c => places.ContainsKey(c.RoomFlagId)).OrderBy(c => c.CapturedAt)
            .Select(c => new FoundFlag(places[c.RoomFlagId].Room, places[c.RoomFlagId].Flag, c.CapturedAt)).ToList();
    }

    /// <summary>The labs of one student, read from the log. A lab whose stop is missing ends with the last thing known about it.</summary>
    private static List<RoomVisit> Visits(List<Room> ordered, List<SessionEvent> events, HashSet<Guid> running)
    {
        var places = ordered.Select((room, i) => (room.Id, i)).ToDictionary(x => x.Id, x => x.i);
        var visits = new List<(RoomVisit Visit, DateTime LastAt)>();

        foreach (var entry in events)
        {
            if (entry.RoomId is not { } roomId || !places.TryGetValue(roomId, out var room)) continue;
            var at = visits.FindLastIndex(v => v.Visit.Room == room);

            if (entry.Type == SessionEventType.LabStarted)
            {
                if (at >= 0 && visits[at].Visit.EndedAt is null) End(at, visits[at].LastAt);
                visits.Add((new RoomVisit(room, entry.At, null, [], []), entry.At));
                continue;
            }

            if (at < 0) continue;
            if (entry.Type == SessionEventType.WrongFlag) visits[at].Visit.WrongAt.Add(entry.At);
            if (entry.Type == SessionEventType.ForeignFlag) visits[at].Visit.Copied.Add(new CopiedFlag(entry.At, entry.Detail ?? ""));
            if (entry.Type == SessionEventType.LabStopped) End(at, entry.At);
            else visits[at] = (visits[at].Visit, entry.At);
        }

        for (var i = 0; i < visits.Count; i++)
        {
            var last = visits.FindLastIndex(v => v.Visit.Room == visits[i].Visit.Room) == i;
            if (visits[i].Visit.EndedAt is null && !(last && running.Contains(ordered[visits[i].Visit.Room].Id))) End(i, visits[i].LastAt);
        }

        return visits.Select(v => v.Visit).ToList();

        void End(int index, DateTime at) => visits[index] = (visits[index].Visit with { EndedAt = at }, at);
    }

    private static IEnumerable<RoomFlag> FlagsOf(Room room) => room.Flags.OrderBy(f => f.Order);

    private static List<Room> Ordered(Session session) => session.Rooms.OrderBy(r => r.Order).Select(r => r.Room!).ToList();

    private static List<BoardRoom> BoardRooms(Session session) =>
        Ordered(session).Select(r => new BoardRoom(r.Slug, r.Title, r.Difficulty.ToString(), r.Points, r.NeedsKali, FlagsOf(r).Select(f => f.Title).ToList())).ToList();

    private static List<HintResponse> Hints(Session session) =>
        session.Hints.OrderByDescending(h => h.SentAt).Select(h => new HintResponse(h.Text, h.SentAt)).ToList();

    private async Task<Session> FindAsync(Guid teacherId, Guid sessionId) =>
        await sessions.GetAsync(teacherId, sessionId) ?? throw new NotFoundException("Session not found.");

    private async Task<Session> FindForStudentAsync(Guid studentId, Guid sessionId) =>
        await sessions.GetForStudentAsync(studentId, sessionId) ?? throw new NotFoundException("Session not found.");

    private static SessionSummary ToSummary(Session s, List<int> solved) => new(s.Id, s.Name, s.GroupId, s.Group?.Name ?? "", s.Status.ToString(),
        s.IsExam, s.DurationMinutes, s.Rooms.Count, s.CreatedAt, s.OpenedAt, s.EndsAt, s.ClosedAt, s.Group?.Students.Count ?? 0, solved);
}
