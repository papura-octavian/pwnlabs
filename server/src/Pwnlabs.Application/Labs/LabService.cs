using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Labs.Dtos;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Domain.Enums;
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
    private readonly ILabGateway _gateway;
    private readonly ILogger<LabService> _logger;

    public LabService(
        ILabRepository labRepository,
        ILabOrchestrator orchestrator,
        IRoomRepository roomRepository,
        IOptions<LabOptions> options,
        IFlagGenerator flagGenerator,
        ISolveRepository solveRepository,
        LabStartGate startGate,
        ILabGateway gateway,
        ILogger<LabService> logger)
    {
        _labRepository = labRepository;
        _orchestrator = orchestrator;
        _roomRepository = roomRepository;
        _options = options.Value;
        _flagGenerator = flagGenerator;
        _solveRepository = solveRepository;
        _startGate = startGate;
        _gateway = gateway;
        _logger = logger;
    }

    public async Task<LabResponse> StartAsync(Guid userId, string roomSlug)
    {
        Room room;
        IDisposable reservation;

        using (await _startGate.EnterAsync())
        {
            room = await CheckCanStartAsync(userId, roomSlug);
            reservation = _startGate.Reserve(userId, room.Id);
        }

        using (reservation)
        {
            return await StartInRoomAsync(userId, room);
        }
    }

    // Labs that are still starting count too: they are not in the database yet.
    private async Task<Room> CheckCanStartAsync(Guid userId, string roomSlug)
    {
        var countUserLabs = await _labRepository.CountActiveByUserAsync(userId) + _startGate.CountStarting(userId);
        if (countUserLabs >= _options.MaxActiveLabsPerUser)
        {
            if (_options.MaxActiveLabsPerUser == 1)
            {
                throw new ConflictException("You already have an active lab. Stop it before starting a new one.");   
            }
            
            throw new ConflictException($"You already have {_options.MaxActiveLabsPerUser} labs open. Stop one of them to start a new one.");
        }

        var countServerLabs = await _labRepository.CountAllRunningAsync() + _startGate.CountStarting();
        if (countServerLabs >= _options.MaxActiveLabsServer)
        {
            throw new ConflictException("The server is at full capacity. Please try again in a few minutes.");
        }

        var room = await _roomRepository.GetPublishedBySlugAsync(roomSlug);

        if (room is null)
        {
            throw new NotFoundException("Room not found.");
        }

        var activeLabs = await _labRepository.GetActiveByUserAsync(userId);
        if (activeLabs.Any(l => l.RoomId == room.Id) || _startGate.IsStarting(userId, room.Id))
        {
            throw new ConflictException("You cannot start two instances of the same lab.");
        }

        if (room.Flags.Count == 0)
        {
            // The catalogue sync refuses a manifest without flags, so this is a broken room row.
            throw new InvalidOperationException($"Room '{room.Slug}' has no flags.");
        }

        return room;
    }

    private async Task<LabResponse> StartInRoomAsync(Guid userId, Room room)
    {
        LabAi? ai = null;
        if (room.UsesAi)
        {
            if (string.IsNullOrWhiteSpace(_options.AiBaseUrl) || string.IsNullOrWhiteSpace(_options.AiModel))
            {
                throw new ConflictException("This room needs an AI model, and this server has none configured.");
            }

            ai = new LabAi(_options.AiBaseUrl, _options.AiModel);
        }

        var labId = Guid.CreateVersion7();

        // One fresh value per room flag. The container gets the values; the database only the hashes.
        var roomFlags = room.Flags.OrderBy(f => f.Order).ToList();
        var flagValues = roomFlags.ToDictionary(f => f.Key, _ => _flagGenerator.Generate());

        var started = await _orchestrator.StartLabAsync(
            new LabSpec(labId, userId, room.Image, room.ContainerPort, flagValues,
                room.Companions.Select(c => new LabCompanion(c.Name, c.Image)).ToList(), ai));

        int publicPort;
        try
        {
            publicPort = _gateway.Open(labId, userId, started.ContainerPort);
        }
        catch
        {
            await _orchestrator.StopLabAsync(started.ContainerId);
            throw;
        }

        var lab = new LabInstance
        {
            Id = labId,
            UserId = userId,
            ContainerId = started.ContainerId,
            Image = room.Image,
            HostPort = publicPort,
            ContainerPort = started.ContainerPort,
            ExpiresAt = DateTime.UtcNow.AddMinutes(_options.LifetimeMinutes),
            RoomId = room.Id,
            Room = room,
            Flags = roomFlags.Select(f => new LabFlag
            {
                LabInstanceId = labId,
                RoomFlagId = f.Id,
                FlagHash = _flagGenerator.Hash(flagValues[f.Key])
            }).ToList()
        };

        try
        {
            _labRepository.Add(lab);
            await _labRepository.SaveChangesAsync();
        }
        catch
        {
            // Without a row nobody could stop this container.
            _gateway.Close(labId);
            await _orchestrator.StopLabAsync(started.ContainerId);
            throw;
        }

        return ToResponse(lab);
    }

    public async Task<List<LabResponse>> GetMyLabsAsync(Guid userId)
    {
        var labs = await _labRepository.GetActiveByUserAsync(userId);

        return labs.Select(ToResponse).ToList();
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

        await StopContainersAsync(lab);
        await _labRepository.SaveChangesAsync();
    }

    public async Task StopAllAsync(Guid userId)
    {
        foreach (var lab in await _labRepository.GetActiveByUserAsync(userId))
        {
            await StopContainersAsync(lab);
        }

        await _labRepository.SaveChangesAsync();
    }

    private async Task StopContainersAsync(LabInstance lab)
    {
        _gateway.Close(lab.Id);
        await _orchestrator.StopLabAsync(lab.ContainerId);
        lab.Status = LabStatus.Stopped;
        lab.StoppedAt = DateTime.UtcNow;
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
        var runningLabIds = labs.Where(l => l.Status == LabStatus.Running).Select(l => l.Id).ToHashSet();
        foreach (var container in containers)
        {
            if (container.LabId is null || !runningLabIds.Contains(container.LabId.Value))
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
        var captured = (await _solveRepository.GetCapturedFlagIdsAsync(userId, lab.RoomId)).ToHashSet();
        var total = lab.Flags.Count;

        if (matched is null)
        {
            return new SubmitFlagResponse
            {
                Correct = false,
                FoundCount = CountFound(lab, captured),
                TotalCount = total,
                RoomCompleted = await _solveRepository.ExistsAsync(userId, lab.RoomId)
            };
        }

        var alreadyFound = captured.Contains(matched.RoomFlagId);
        var alreadySolved = await _solveRepository.ExistsAsync(userId, lab.RoomId);

        if (!alreadyFound)
        {
            _solveRepository.AddCapture(new FlagCapture
            {
                UserId = userId,
                RoomFlagId = matched.RoomFlagId
            });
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
            });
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
        var room = await _roomRepository.GetPublishedBySlugAsync(roomSlug)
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
    private LabResponse ToResponse(LabInstance lab)
    {
        return new LabResponse
        {
            Id = lab.Id,
            Url = $"http://{_options.PublicHost}:{lab.HostPort}",
            Status = lab.Status.ToString(),
            RoomSlug = lab.Room?.Slug ?? string.Empty,
            RoomTitle = lab.Room?.Title ?? string.Empty,
            CreatedAt = lab.CreatedAt,
            ExpiresAt = lab.ExpiresAt
        };
    }
}
