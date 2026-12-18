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

    public LabService(
        ILabRepository labRepository,
        ILabOrchestrator orchestrator,
        IRoomRepository roomRepository,
        IOptions<LabOptions> options,
        IFlagGenerator flagGenerator,
        ISolveRepository solveRepository)
    {
        _labRepository = labRepository;
        _orchestrator = orchestrator;
        _roomRepository = roomRepository;
        _options = options.Value;
        _flagGenerator = flagGenerator;
        _solveRepository = solveRepository;
    }

    public async Task<LabResponse> StartAsync(Guid userId, string roomSlug)
    {
        var countUserLabs = await _labRepository.CountActiveByUserAsync(userId);
        if (countUserLabs >= _options.MaxActiveLabsPerUser)
        {
            if (_options.MaxActiveLabsPerUser == 1)
            {
                throw new ConflictException("You already have an active lab. Stop it before starting a new one.");   
            }
            
            throw new ConflictException($"You already have {_options.MaxActiveLabsPerUser} labs open. Stop one of them to start a new one.");
        }

        var countServerLabs = await _labRepository.CountAllRunningAsync();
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
        if (activeLabs.Any(l => l.RoomId == room.Id))
        {
            throw new ConflictException("You cannot start two instances of the same lab.");
        }

        var labId = Guid.CreateVersion7();
        var flag = _flagGenerator.Generate();
        var flagHash = _flagGenerator.Hash(flag);

        var started = await _orchestrator.StartLabAsync(room.Image, room.ContainerPort, labId, userId, flag);

        var lab = new LabInstance
        {
            Id = labId,
            UserId = userId,
            ContainerId = started.ContainerId,
            Image = room.Image,
            HostPort = started.HostPort,
            ExpiresAt = DateTime.UtcNow.AddMinutes(_options.LifetimeMinutes),
            FlagHash = flagHash,
            RoomId = room.Id,
            Room = room
        };

        _labRepository.Add(lab);
        await _labRepository.SaveChangesAsync();

        return ToResponse(lab);
    }

    public async Task<List<LabResponse>> GetMyLabsAsync(Guid userId)
    {
        var labs = await _labRepository.GetActiveByUserAsync(userId);

        return labs.Select(l => ToResponse(l)).ToList();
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

        await _orchestrator.StopLabAsync(lab.ContainerId);
        lab.Status = LabStatus.Stopped;
        lab.StoppedAt = DateTime.UtcNow;
        await _labRepository.SaveChangesAsync();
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
                await _orchestrator.StopLabAsync(lab.ContainerId);
                lab.Status = LabStatus.Stopped;
                lab.StoppedAt = DateTime.UtcNow;
                stoppedCount++;
            }
            catch (Exception)
            {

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

        var runningLabIds = labs.Select(l => l.Id).ToHashSet();
        foreach (var container in containers)
        {
            if (container.LabId is null || !runningLabIds.Contains(container.LabId.Value))
            {
                await _orchestrator.StopLabAsync(container.ContainerId);
            }
        }

        await _orchestrator.RemoveOrphanNetworksAsync();

    }

    public async Task<SubmitFlagResponse> SubmitFlagAsync(Guid userId, Guid labId, string flag)
    {
        var lab = await _labRepository.GetByIdAsync(labId);

        if (lab is null)
        {
            throw new NotFoundException("Lab not found");
        }

        if (lab.UserId != userId)
        {
            throw new NotFoundException("Lab not found");
        }

        var hashedFlag = _flagGenerator.Hash(flag);
        var correct = CryptographicOperations.FixedTimeEquals(
            Convert.FromHexString(lab.FlagHash),
            Convert.FromHexString(hashedFlag));
        
        var alreadySolved = await _solveRepository.ExistsAsync(userId, lab.RoomId);

        if (correct && !alreadySolved)
        {
            _solveRepository.Add(new Solve
            {
                UserId = userId,
                RoomId = lab.RoomId,
            });
            await _solveRepository.SaveChangesAsync();
        }

        return new SubmitFlagResponse { Correct = correct};
    }

    public async Task<List<string>> GetMySolvedRoomsAsync(Guid userId)
    {
        return await _solveRepository.GetSolvedRoomSlugsAsync(userId);
    }
    private static LabResponse ToResponse(LabInstance lab)
    {
        return new LabResponse
        {
            Id = lab.Id,
            Url = $"http://127.0.0.1:{lab.HostPort}",
            Status = lab.Status.ToString(),
            RoomSlug = lab.Room?.Slug ?? string.Empty,
            RoomTitle = lab.Room?.Title ?? string.Empty,
            CreatedAt = lab.CreatedAt,
            ExpiresAt = lab.ExpiresAt
        };
    }
}
