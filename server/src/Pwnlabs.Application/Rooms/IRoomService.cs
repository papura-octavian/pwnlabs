using Pwnlabs.Application.Rooms.Dtos;

namespace Pwnlabs.Application.Rooms;

public interface IRoomService
{
    Task<List<RoomResponse>> GetAllAsync(Guid? teacherId = null);
    Task<RoomResponse> GetBySlugAsync(string slug, Guid? teacherId = null);
    Task<List<string>> GetStarredAsync(Guid teacherId);
    Task SetStarAsync(string slug, Guid teacherId, bool starred);
}