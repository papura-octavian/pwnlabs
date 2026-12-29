using Microsoft.Extensions.Options;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Rooms.Dtos;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Rooms;

public class RoomService : IRoomService
{
    private readonly IRoomRepository _roomRepository;
    private readonly LabOptions _limits;

    public RoomService(IRoomRepository roomRepository, IOptions<LabOptions> limits)
    {
        _roomRepository = roomRepository;
        _limits = limits.Value;
    }

    public async Task<List<RoomResponse>> GetAllAsync(Guid? teacherId = null)
    {
        var rooms = await _roomRepository.GetPublishedAsync(teacherId);
        var installed = teacherId is { } id ? (await _roomRepository.GetInstalledAsync(id)).ToDictionary(i => i.RoomId, i => i.InstalledAt) : [];

        return rooms.Select(room => ForTeacher(room) with
        {
            Added = room.OwnerId is not null ? room.CreatedAt : installed.TryGetValue(room.Id, out var at) ? at : null
        }).ToList();
    }

    public async Task<RoomResponse> GetBySlugAsync(string slug, Guid? teacherId = null)
    {
        var room = await _roomRepository.GetPublishedBySlugAsync(slug, teacherId);
        
        if (room is null)
        {
            throw new NotFoundException("Room not found.");
        }

        return ForTeacher(room);
    }

    public Task<List<string>> GetStarredAsync(Guid teacherId) => _roomRepository.GetStarredSlugsAsync(teacherId);

    public async Task SetStarAsync(string slug, Guid teacherId, bool starred)
    {
        // Only rooms this teacher can see: the room of a colleague is not found here either.
        var room = await _roomRepository.GetPublishedBySlugAsync(slug, teacherId) ?? throw new NotFoundException("Room not found.");

        await (starred ? _roomRepository.StarAsync(teacherId, room.Id) : _roomRepository.UnstarAsync(teacherId, room.Id));
    }

    private RoomResponse ForTeacher(Room room) => ToResponse(room) with
    {
        Version = room.Version,
        NeedsRoot = room.NeedsRoot || room.Companions.Any(c => c.NeedsRoot),
        StoreSlug = room.OwnerId is null ? room.CatalogSlug : null,
        Resources = new RoomResourcesResponse(room.UsualMemoryMb, _limits.MaxLabMemoryMb(room), _limits.CpuLimit * (1 + room.Companions.Count))
    };

    public static RoomResponse ToResponse(Room room)
    {
        return new RoomResponse
        {
            Slug = room.Slug,
            Title = room.Title,
            Description = room.Description,
            Category = room.Category.ToString(),
            Topic = room.Topic,
            Difficulty = room.Difficulty.ToString(),
            Points = room.Points,
            Players = room.Players,
            NeedsKali = room.NeedsKali,
            IsMachine = room.Ports.Count > 0,
            UsesAi = room.UsesAi,
            Verification = room.OwnerId is null ? null : room.Verification.ToString(),
            StartingAccount = room.StartingUsername is not null && room.StartingPassword is not null
                ? new RoomAccountResponse(room.StartingUsername, room.StartingPassword)
                : null,
            HiddenFlags = room.HiddenFlags,
            Flags = room.Flags
                .OrderBy(f => f.Order)
                .Select(f => new RoomFlagResponse(f.Key, f.Title, f.Hint))
                .ToList()
        };
    }
}