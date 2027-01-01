using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Application.Labs.Dtos;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Domain.Enums;
using Pwnlabs.Application.Sessions;
using Pwnlabs.Application.Server;
using System.Security.Cryptography;

namespace Pwnlabs.Application.Labs;

public class LabService : ILabService
{
    private readonly ILabRepository _labRepository;
    private readonly ILabOrchestrator _orchestrator;
    private readonly IRoomRepository _roomRepository;
    private readonly LabOptions _options;
    private readonly IFlagGenerator _flagGenerator;
    private readonly ISolveRepository _solveRepository;
    private readonly LabStartGate _startGate;
    private readonly DuelQueue _duels;
    private readonly IDesktopService _desktops;
    private readonly ILabGateway _gateway;
    private readonly ISessionRepository _sessions;
    private readonly ISessionNotifier _notifier;
    private readonly IServerCapacity _capacity;
    private readonly IAiRoutes _aiRoutes;
    private readonly ILogger<LabService> _logger;
    private const string ServerIsFull = "The server is at full capacity. Please try again in a few minutes.";

    public LabService(
        ILabRepository labRepository,
        ILabOrchestrator orchestrator,
        IRoomRepository roomRepository,
        IOptions<LabOptions> options,
        IFlagGenerator flagGenerator,
        ISolveRepository solveRepository,
        LabStartGate startGate,
        DuelQueue duels,
        IDesktopService desktops,
        ILabGateway gateway,
        ISessionRepository sessions,
        ISessionNotifier notifier,
        IServerCapacity capacity,
        IAiRoutes aiRoutes,
        ILogger<LabService> logger)
    {
        _labRepository = labRepository;
        _orchestrator = orchestrator;
        _roomRepository = roomRepository;
        _options = options.Value;
        _flagGenerator = flagGenerator;
        _solveRepository = solveRepository;
        _startGate = startGate;
        _duels = duels;
        _desktops = desktops;
        _gateway = gateway;
        _sessions = sessions;
        _notifier = notifier;
        _capacity = capacity;
        _aiRoutes = aiRoutes;
        _logger = logger;
    }

    public async Task<LabResponse> StartAsync(Guid userId, string roomSlug, Guid? sessionId = null)
    {
        var session = sessionId is null ? null : await FindOpenSessionAsync(userId, sessionId.Value);
        Room room;
        IDisposable reservation;

        using (await _startGate.EnterAsync())
        {
            room = await CheckCanStartAsync(userId, roomSlug, session);
            if (session is not null && room.Players > 1) throw new ConflictException("This room is a duel. Look for a rival to start it.");
            reservation = _startGate.Reserve(userId, room.Id);
        }

        using (reservation)
        {
            return (await StartInRoomAsync([userId], room, session))[0];
        }
    }

    public async Task<LabResponse?> JoinDuelAsync(Guid studentId, string roomSlug, Guid sessionId)
    {
        var session = await FindOpenSessionAsync(studentId, sessionId);
        var room = session.Rooms.Select(r => r.Room!).FirstOrDefault(r => r.Slug == roomSlug) ?? throw new NotFoundException("Room not found.");
        if (room.Players != 2) throw new ConflictException("This room is not a duel.");

        Guid rivalId;
        IDisposable own, rivals;
        using (await _startGate.EnterAsync())
        {
            // A classmate found this student: the duel is starting, or it already runs.
            if (_startGate.IsStarting(studentId, room.Id)) return null;
            var running = (await _labRepository.GetActiveByUserAsync(studentId)).FirstOrDefault(l => l.RoomId == room.Id && l.SessionId == session.Id);
            if (running is not null) return ToResponse(running, session);

            await CheckCanStartAsync(studentId, roomSlug, session);
            if (_duels.Match(session.Id, room.Id, studentId, DateTime.UtcNow) is not { } found) return null;

            try
            {
                SessionRules.EnsureCanWork(session, found, DateTime.UtcNow);
                await CheckCanStartAsync(found, roomSlug, session, places: 2);
            }
            catch (ConflictException)
            {
                // The classmate started another lab in the meantime; this student keeps waiting.
                _duels.Match(session.Id, room.Id, studentId, DateTime.UtcNow);
                return null;
            }

            rivalId = found;
            own = _startGate.Reserve(studentId, room.Id);
            rivals = _startGate.Reserve(rivalId, room.Id);
        }

        using (own)
        using (rivals)
        {
            return (await StartInRoomAsync([rivalId, studentId], room, session))[1];
        }
    }

    public void LeaveDuelQueue(Guid studentId) => _duels.Leave(studentId);

    private async Task<Session> FindOpenSessionAsync(Guid studentId, Guid sessionId)
    {
        var session = await _sessions.GetForStudentAsync(studentId, sessionId) ?? throw new NotFoundException("Session not found.");
        SessionRules.EnsureCanWork(session, studentId, DateTime.UtcNow);
        return session;
    }

    // One line in the student's log; the open pages of the session then load it again.
    private void Log(LabInstance lab, SessionEventType type, string? detail = null)
    {
        if (lab.SessionId is null) return;
        _sessions.AddEvent(new SessionEvent
        {
            SessionId = lab.SessionId.Value,
            StudentId = lab.UserId,
            RoomId = lab.RoomId,
            Type = type,
            Detail = detail
        });
    }

    // Labs that are still starting count too: they are not in the database yet.
    private async Task<Room> CheckCanStartAsync(Guid userId, string roomSlug, Session? session, int places = 1)
    {
        var limits = await _capacity.GetLimitsAsync();
        var countUserLabs = await _labRepository.CountActiveByUserAsync(userId) + _startGate.CountStarting(userId);
        if (countUserLabs >= limits.LabsEach)
        {
            if (limits.LabsEach == 1)
            {
                throw new ConflictException("You already have an active lab. Stop it before starting a new one.");
            }

            throw new ConflictException($"You already have {limits.LabsEach} labs open. Stop one of them to start a new one.");
        }

        var countServerLabs = await _labRepository.CountAllRunningAsync() + _startGate.CountStarting();
        if (countServerLabs + places > limits.LabLimit)
        {
            throw new ConflictException(ServerIsFull);
        }

        // In a session, only the rooms the teacher chose.
        var room = session is null
            ? await _roomRepository.GetPublishedBySlugAsync(roomSlug, userId)
            : session.Rooms.Select(r => r.Room).FirstOrDefault(r => r!.Slug == roomSlug);

        if (room is null)
        {
            throw new NotFoundException("Room not found.");
        }

        // The desktops and the labs share the memory. A lab that is still starting counts as the heaviest room.
        var used = (await _capacity.GetUseAsync()).MemoryMb + (long)_startGate.CountStarting() * limits.StudentMb;
        if (used + (long)places * _options.UsualStudentMemoryMb(room) > limits.MemoryMb)
        {
            throw new ConflictException(ServerIsFull);
        }

        var activeLabs = await _labRepository.GetActiveByUserAsync(userId);
        if (activeLabs.Any(l => l.RoomId == room.Id) || _startGate.IsStarting(userId, room.Id))
        {
            throw new ConflictException("You cannot start two instances of the same lab.");
        }

        if (room.Flags.Count == 0)
        {
            // A room.json without flags is refused, so this is a broken room row.
            throw new InvalidOperationException($"Room '{room.Slug}' has no flags.");
        }

        return room;
    }

    /// <summary>Starts the containers and gives each player a lab of their own: an address, flags and an end.</summary>
    private async Task<List<LabResponse>> StartInRoomAsync(Guid[] players, Room room, Session? session)
    {
        LabAi? ai = null;
        if (room.UsesAi)
        {
            // In a session it is the choice of its teacher.
            var teacherId = session?.Group?.TeacherId ?? players[0];
            var chosen = await _roomRepository.GetChosenModelAsync(teacherId, room) ?? _aiRoutes.UsualOf(room);
            ai = await _aiRoutes.GetAsync(chosen, teacherId, players, session?.Id);
        }

        var labIds = players.Select(_ => Guid.CreateVersion7()).ToArray();
        var lifetimeEndsAt = DateTime.UtcNow.AddMinutes(_options.LifetimeMinutes);
        var expiresAt = players.Select(p => EndOfLab(session, p, lifetimeEndsAt)).ToArray();

        // One fresh value per room flag. The container gets the values; the database only the hashes.
        var roomFlags = room.Flags.OrderBy(f => f.Order).ToList();
        var values = Enumerable.Range(0, room.Players)
            .Select(_ => roomFlags.ToDictionary(f => f.Key, _ => _flagGenerator.Generate())).ToList();

        var containerFlags = room.Players == 1
            ? values[0]
            : values.SelectMany((own, i) => own.Select(f => (Key: $"p{i + 1}_{f.Key}", f.Value))).ToDictionary(f => f.Key, f => f.Value);

        var started = await _orchestrator.StartLabAsync(
            new LabSpec(labIds[0], players[0], room.Image, room.ContainerPort, containerFlags,
                LabCompanion.Of(room), ai, room.Players,
                room.Players == 1 ? null : DuelSettings(players, session, expiresAt.Min()), room.NeedsRoot));

        var labs = new List<LabInstance>();
        try
        {
            for (var i = 0; i < players.Length; i++)
            {
                var containerPort = i == 0 ? started.ContainerPort : started.RivalPort;
                var lab = new LabInstance
                {
                    Id = labIds[i],
                    UserId = players[i],
                    ContainerId = started.ContainerId,
                    Image = room.Image,
                    HostPort = _gateway.Open(labIds[i], players[i], containerPort),
                    ContainerPort = containerPort,
                    ExpiresAt = expiresAt[i],
                    LifetimeEndsAt = lifetimeEndsAt,
                    SessionId = session?.Id,
                    RoomId = room.Id,
                    Room = room,
                    Flags = roomFlags.Select(f => new LabFlag
                    {
                        LabInstanceId = labIds[i],
                        RoomFlagId = f.Id,
                        FlagHash = _flagGenerator.Hash(values[i][f.Key])
                    }).ToList()
                };

                labs.Add(lab);
                _labRepository.Add(lab);
                Log(lab, SessionEventType.LabStarted, players.Length == 1 ? null : $"against {NameOf(session, players[1 - i])}");
            }

            await _labRepository.SaveChangesAsync();
        }
        catch
        {
            // Without a row nobody could stop these containers.
            foreach (var labId in labIds) _gateway.Close(labId);
            await _orchestrator.StopLabAsync(started.ContainerId);
            throw;
        }

        foreach (var lab in labs) await _desktops.LinkLabAsync(lab, room);
        if (session is not null) await _notifier.ChangedAsync(session);
        return labs.Select(lab => ToResponse(lab, session)).ToList();
    }

    private static DateTime EndOfLab(Session? session, Guid userId, DateTime lifetimeEndsAt) =>
        EndOfSession(session, userId) is { } end && end < lifetimeEndsAt ? end : lifetimeEndsAt;

    private static DateTime? EndOfSession(Session? session, Guid userId) =>
        session is null ? null : SessionRules.EndFor(session, userId);

    // Outside a session a teacher tries the room alone: the other side stays as it is.
    private static Dictionary<string, string> DuelSettings(Guid[] players, Session? session, DateTime end) => new()
    {
        ["PWNLABS_PLAYER_1"] = players.Length == 1 ? "You" : NameOf(session, players[0]),
        ["PWNLABS_PLAYER_2"] = players.Length == 1 ? "Practice rival" : NameOf(session, players[1]),
        ["PWNLABS_MINUTES"] = ((int)(end - DateTime.UtcNow).TotalMinutes).ToString()
    };

    private static string NameOf(Session? session, Guid studentId)
    {
        var student = session?.Group?.Students.FirstOrDefault(s => s.Id == studentId);
        return student?.FullName ?? student?.Username ?? "Rival";
    }

    public async Task<List<LabResponse>> GetMyLabsAsync(Guid userId)
    {
        var result = new List<LabResponse>();
        var labs = await _labRepository.GetActiveByUserAsync(userId);
        // Outside a session only a teacher has labs, with the Kali of the server.
        var hasKali = labs.Any(l => l.SessionId is null) && await _desktops.IsOfferedAsync();
        foreach (var lab in labs)
        {
            var captured = (await _solveRepository.GetCapturedFlagIdsAsync(userId, lab.RoomId, lab.SessionId)).ToHashSet();
            var response = ToResponse(lab, lab.Session) with { FoundFlags = CountFound(lab, captured) };
            result.Add(lab.SessionId is null ? response with { HasDesktop = hasKali } : response);
        }

        return result;
    }

    public async Task<LabResponse> ExtendAsync(Guid userId, Guid labId)
    {
        var lab = await _labRepository.GetByIdAsync(labId);
        if (lab is null || lab.UserId != userId) throw new NotFoundException("Lab not found.");

        var now = DateTime.UtcNow;
        if (lab.Status != LabStatus.Running || lab.ExpiresAt <= now) throw new ConflictException("This lab has stopped.");

        var session = lab.SessionId is null ? null : await FindOpenSessionAsync(userId, lab.SessionId.Value);
        var extension = ExtensionOf(lab, session) ?? throw new ConflictException("No time can be added to this lab.");
        if (extension.Left == 0) throw new ConflictException("You added all the time you can. Your teacher can add more.");
        if (extension.Minutes == 0) throw new ConflictException("This lab already runs until the session ends.");
        if (!extension.AnyTime && lab.ExpiresAt > now.AddMinutes(extension.WindowMinutes))
        {
            throw new ConflictException($"You can add time again when {extension.WindowMinutes} minutes are left.");
        }

        LabTime.Add(lab, EndOfSession(session, userId), _options.ExtendMinutes);
        lab.TimesExtended++;
        Log(lab, SessionEventType.TimeAdded, $"{extension.Minutes} min");
        await _labRepository.SaveChangesAsync();
        if (session is not null) await _notifier.ChangedAsync(session);
        return ToResponse(lab, session);
    }

    /// <summary>What the "Add time" button of this lab can do now. Null: there is no button.</summary>
    private LabExtension? ExtensionOf(LabInstance lab, Session? session)
    {
        // The two players of a duel share one lab and one clock, so only the teacher gives them time.
        if (_options.ExtendMinutes <= 0 || lab.Room is { Players: > 1 }) return null;
        if (lab.SessionId is not null && (session is null || _options.MaxExtensions <= 0)) return null;

        var end = EndOfSession(session, lab.UserId);
        if (LabTime.StopsEarly(lab, end)) return null;

        var minutes = LabTime.MinutesToGet(lab, end, _options.ExtendMinutes);
        return new LabExtension(minutes,
            lab.SessionId is null ? null : Math.Max(0, _options.MaxExtensions - lab.TimesExtended),
            lab.TimesExtended == 0, _options.ExtendWindowMinutes, minutes < _options.ExtendMinutes);
    }

    public async Task StopAsync(Guid userId, Guid labId)
    {
        var lab = await _labRepository.GetByIdAsync(labId);

        if (lab is null || lab.UserId != userId)
        {
            throw new NotFoundException("Lab not found.");
        }

        if (lab.Status != LabStatus.Running)
        {
            return;
        }

        // The student does not wait for Docker: the lab is closed at once, its containers go after that.
        _gateway.Close(lab.Id);
        var containersAreFree = true;
        if (lab.Room is { Players: > 1 })
        {
            containersAreFree = await LeaveDuelAsync(lab);
        }
        else
        {
            MarkStopped(lab);
            await _labRepository.SaveChangesAsync();
        }

        if (containersAreFree) _ = RemoveContainersAsync(lab.ContainerId);

        if (lab.SessionId is not null && await _sessions.GetForStudentAsync(userId, lab.SessionId.Value) is { } session)
        {
            await _notifier.ChangedAsync(session);
        }
    }

    public async Task StopManyAsync(IReadOnlyList<LabInstance> labs)
    {
        foreach (var lab in labs) _gateway.Close(lab.Id);

        foreach (var lab in labs) MarkStopped(lab);

        await _labRepository.SaveChangesAsync();
        _ = Parallel.ForEachAsync(labs.Select(l => l.ContainerId).Distinct().ToList(), new ParallelOptions { MaxDegreeOfParallelism = 8 },
            async (containerId, _) => await RemoveContainersAsync(containerId));
    }

    // Uses only the orchestrator and the logger, which outlive the request.
    private async Task RemoveContainersAsync(string containerId)
    {
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                await _orchestrator.StopLabAsync(containerId);
                return;
            }
            catch (Exception ex)
            {
                // After the last try it stays until the API starts again and cleans up.
                _logger.LogError(ex, "Could not stop container {ContainerId}, attempt {Attempt}", containerId, attempt);
                await Task.Delay(TimeSpan.FromSeconds(2 * attempt), CancellationToken.None);
            }
        }
    }

    public Task TellRoomsAsync(IReadOnlyDictionary<string, string> lines) =>
        Parallel.ForEachAsync(lines, new ParallelOptions { MaxDegreeOfParallelism = 8 }, async (line, _) =>
        {
            try
            {
                await _orchestrator.TellRoomAsync(line.Key, line.Value);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Could not tell container {ContainerId}: {Line}", line.Key, line.Value);
            }
        });

    public async Task StopAllAsync(Guid userId)
    {
        await _desktops.StopAsync(userId);
        foreach (var lab in await _labRepository.GetActiveByUserAsync(userId))
        {
            await StopContainersAsync(lab);
        }

        await _labRepository.SaveChangesAsync();
    }

    private async Task StopContainersAsync(LabInstance lab)
    {
        _gateway.Close(lab.Id);

        if (lab.Room is { Players: > 1 })
        {
            if (await LeaveDuelAsync(lab)) await _orchestrator.StopLabAsync(lab.ContainerId);
            return;
        }

        await _orchestrator.StopLabAsync(lab.ContainerId);
        MarkStopped(lab);
    }

    /// <summary>
    /// A duel is shared: its containers stay until the second player leaves too. One at a time, or two
    /// players leaving together would each see the other one still there. True for the last player.
    /// </summary>
    private async Task<bool> LeaveDuelAsync(LabInstance lab)
    {
        using (await _startGate.EnterAsync())
        {
            MarkStopped(lab);
            await _labRepository.SaveChangesAsync();
            if (!await _labRepository.AnyOtherRunningAsync(lab.ContainerId, lab.Id)) return true;

            await _desktops.UnlinkLabAsync(lab.Id);
            return false;
        }
    }

    private void MarkStopped(LabInstance lab)
    {
        lab.Status = LabStatus.Stopped;
        lab.StoppedAt = DateTime.UtcNow;
        Log(lab, SessionEventType.LabStopped);
    }

    public async Task<int> ExpireLabsAsync()
    {
        var expired = await _labRepository.GetExpiredRunningAsync(DateTime.UtcNow);

        if (expired.Count == 0)
        {
            return 0;
        }

        int stoppedCount = 0;
        foreach (var lab in expired)
        {
            try
            {
                await StopContainersAsync(lab);
                stoppedCount++;
            }
            catch (Exception ex)
            {
                // It stays Running, so the next round tries again.
                _logger.LogError(ex, "Could not stop the expired lab {LabId} (container {ContainerId})", lab.Id, lab.ContainerId);
            }
        }

        if (stoppedCount > 0)
        {
            await _labRepository.SaveChangesAsync();
        }

        return stoppedCount;
    }

    public async Task ReconcileAsync()
    {
        var labs = await _labRepository.GetAllRunningAsync();
        var containers = await _orchestrator.ListManagedContainersAsync();

        var failedCount = 0;
        var containerIds = containers.Select(c => c.ContainerId).ToHashSet();
        foreach (var lab in labs)
        {

            if (!containerIds.Contains(lab.ContainerId))
            {
                lab.Status = LabStatus.Failed;
                lab.StoppedAt = DateTime.UtcNow;
                failedCount++;
            }
        }

        if (failedCount > 0)
        {
            await _labRepository.SaveChangesAsync();
        }

        // Labs marked Failed above are left out, so their companion containers get removed too.
        // Compared by container, because the two labs of a duel share theirs.
        var inUse = labs.Where(l => l.Status == LabStatus.Running).Select(l => l.ContainerId).ToHashSet();
        var runningLabIds = containers.Where(c => inUse.Contains(c.ContainerId)).Select(c => c.LabId).ToHashSet();
        foreach (var container in containers)
        {
            if (container.LabId is null || !runningLabIds.Contains(container.LabId))
            {
                await _orchestrator.StopLabAsync(container.ContainerId);
            }
        }

        await _orchestrator.RemoveOrphanNetworksAsync();

        // The ports were closed when the API stopped: open them again for the labs that still run.
        foreach (var lab in labs.Where(l => l.Status == LabStatus.Running))
        {
            try
            {
                _gateway.Open(lab.Id, lab.UserId, lab.ContainerPort, lab.HostPort);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Could not open port {Port} again for lab {LabId}", lab.HostPort, lab.Id);
            }
        }
    }

    public async Task<SubmitFlagResponse> SubmitFlagAsync(Guid userId, Guid labId, string flag)
    {
        var lab = await _labRepository.GetByIdAsync(labId);

        if (lab is null || lab.UserId != userId)
        {
            throw new NotFoundException("Lab not found");
        }

        var session = lab.SessionId is null ? null : await FindOpenSessionAsync(userId, lab.SessionId.Value);

        // Compare the submitted hash with every flag of the lab. Each comparison takes the
        // same time whatever the hashes are, so timing does not tell which flag is close.
        var submittedHash = Convert.FromHexString(_flagGenerator.Hash(flag));
        LabFlag? matched = null;

        foreach (var labFlag in lab.Flags)
        {
            if (CryptographicOperations.FixedTimeEquals(Convert.FromHexString(labFlag.FlagHash), submittedHash))
            {
                matched = labFlag;
            }
        }

        // Progress belongs to the user and the room, not to this lab: it survives a stopped lab.
        var captured = (await _solveRepository.GetCapturedFlagIdsAsync(userId, lab.RoomId, lab.SessionId)).ToHashSet();
        var total = lab.Flags.Count;

        if (matched is null)
        {
            if (session is not null)
            {
                // Every lab has its own flags, so a colleague's flag can only come from the colleague.
                var owner = await _sessions.FindFlagOwnerAsync(session.Id, _flagGenerator.Hash(flag), userId);
                if (owner is null) Log(lab, SessionEventType.WrongFlag);
                else Log(lab, SessionEventType.ForeignFlag, owner.FullName ?? owner.Username);
                await _sessions.SaveChangesAsync();
                await _notifier.ChangedAsync(session);
            }

            return new SubmitFlagResponse
            {
                Correct = false,
                FoundCount = CountFound(lab, captured),
                TotalCount = total,
                RoomCompleted = await _solveRepository.ExistsAsync(userId, lab.RoomId, lab.SessionId)
            };
        }

        var alreadyFound = captured.Contains(matched.RoomFlagId);
        var alreadySolved = await _solveRepository.ExistsAsync(userId, lab.RoomId, lab.SessionId);

        if (!alreadyFound)
        {
            _solveRepository.AddCapture(new FlagCapture
            {
                UserId = userId,
                RoomFlagId = matched.RoomFlagId,
                SessionId = lab.SessionId
            });
            Log(lab, SessionEventType.FlagFound, matched.RoomFlag?.Title);
            captured.Add(matched.RoomFlagId);
        }

        var found = CountFound(lab, captured);
        var completed = found == total;

        // The room counts as solved only once every flag has been found.
        if (completed && !alreadySolved)
        {
            _solveRepository.Add(new Solve
            {
                UserId = userId,
                RoomId = lab.RoomId,
                SessionId = lab.SessionId
            });
            Log(lab, SessionEventType.RoomCompleted);
        }

        // A teacher who finds every flag of their own room has shown that it can be solved.
        if (completed && lab.SessionId is null && lab.Room is { Verification: RoomVerification.NotTested } room && room.OwnerId == userId)
        {
            room.Verification = RoomVerification.Manual;
            await _roomRepository.SaveChangesAsync();
        }

        // The last flag was just found: the lab has done its job and frees its place on the server soon.
        // A lab started again after that keeps its full time.
        var finishedNow = completed && !alreadyFound;
        if (finishedNow)
        {
            ShortenLifetime(lab);
        }

        if (!alreadyFound || (completed && !alreadySolved))
        {
            // The repositories share one DbContext, so this also saves the new expiry of the lab.
            await _solveRepository.SaveChangesAsync();
            if (session is not null) await _notifier.ChangedAsync(session);
        }

        return new SubmitFlagResponse
        {
            Correct = true,
            FlagKey = matched.RoomFlag?.Key,
            FlagTitle = matched.RoomFlag?.Title,
            AlreadyFound = alreadyFound,
            FoundCount = found,
            TotalCount = total,
            RoomCompleted = completed || alreadySolved,
            LabExpiresAt = finishedNow ? lab.ExpiresAt : null
        };
    }

    private void ShortenLifetime(LabInstance lab)
    {
        var end = DateTime.UtcNow.AddMinutes(_options.MinutesAfterCompletion);
        if (end < lab.ExpiresAt)
        {
            lab.ExpiresAt = end;
        }
    }

    public async Task<RoomProgressResponse> GetMyRoomProgressAsync(Guid userId, string roomSlug)
    {
        var room = await _roomRepository.GetPublishedBySlugAsync(roomSlug, userId)
            ?? throw new NotFoundException("Room not found.");

        var captured = (await _solveRepository.GetCapturedFlagIdsAsync(userId, room.Id)).ToHashSet();

        return new RoomProgressResponse
        {
            FoundFlags = room.Flags
                .OrderBy(f => f.Order)
                .Where(f => captured.Contains(f.Id))
                .Select(f => f.Key)
                .ToList(),
            TotalFlags = room.Flags.Count,
            Completed = await _solveRepository.ExistsAsync(userId, room.Id)
        };
    }

    // How many of this lab's flags the user has found (captures of removed flags do not count).
    private static int CountFound(LabInstance lab, HashSet<Guid> captured)
    {
        return lab.Flags.Count(f => captured.Contains(f.RoomFlagId));
    }

    public async Task<List<string>> GetMySolvedRoomsAsync(Guid userId)
    {
        return await _solveRepository.GetSolvedRoomSlugsAsync(userId);
    }

    private LabResponse ToResponse(LabInstance lab, Session? session)
    {
        return new LabResponse
        {
            Id = lab.Id,
            Url = $"http://{_options.PublicHost}:{lab.HostPort}",
            Status = lab.Status.ToString(),
            SessionId = lab.SessionId,
            SessionName = lab.Session?.Name,
            HasDesktop = lab.Session is { HasDesktop: true, Status: SessionStatus.Open },
            NeedsKali = lab.Room?.NeedsKali ?? false,
            IsMachine = lab.Room?.Ports.Count > 0,
            TotalFlags = lab.Flags.Count,
            RoomSlug = lab.Room?.Slug ?? string.Empty,
            RoomTitle = lab.Room?.Title ?? string.Empty,
            CreatedAt = lab.CreatedAt,
            ExpiresAt = lab.ExpiresAt,
            Extension = ExtensionOf(lab, session)
        };
    }
}
