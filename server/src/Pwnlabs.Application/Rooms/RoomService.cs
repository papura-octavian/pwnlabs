using Pwnlabs.Application.Rooms.Dtos;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Rooms;

public class RoomService : IRoomService
{
    private readonly IRoomRepository _roomRepository;

    public RoomService(IRoomRepository roomRepository)
    {
        _roomRepository = roomRepository;
    }

    public async Task<List<RoomResponse>> GetAllAsync(Guid? teacherId = null)
    {
        var rooms = await _roomRepository.GetPublishedAsync(teacherId);

        var responses = new List<RoomResponse>();
        foreach (var room in rooms)
        {
            responses.Add(ToResponse(room));
        }

        return responses;
    }
    public async Task<RoomResponse> GetBySlugAsync(string slug, Guid? teacherId = null)
    {
        var room = await _roomRepository.GetPublishedBySlugAsync(slug, teacherId);
        
        if (room is null)
        {
            throw new NotFoundException("Room not found.");
        }

        return ToResponse(room);
    }

    public Task<List<string>> GetStarredAsync(Guid teacherId) => _roomRepository.GetStarredSlugsAsync(teacherId);

    public async Task SetStarAsync(string slug, Guid teacherId, bool starred)
    {
        // Only rooms this teacher can see: the room of a colleague is not found here either.
        var room = await _roomRepository.GetPublishedBySlugAsync(slug, teacherId) ?? throw new NotFoundException("Room not found.");

        await (starred ? _roomRepository.StarAsync(teacherId, room.Id) : _roomRepository.UnstarAsync(teacherId, room.Id));
    }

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
            UsesAi = room.UsesAi,
            Verification = room.OwnerId is null ? null : room.Verification.ToString(),
            StartingAccount = room.StartingUsername is not null && room.StartingPassword is not null
                ? new RoomAccountResponse(room.StartingUsername, room.StartingPassword)
                : null,
            Flags = room.Flags
                .OrderBy(f => f.Order)
                .Select(f => new RoomFlagResponse(f.Key, f.Title, f.Hint))
                .ToList()
        };
    }
}