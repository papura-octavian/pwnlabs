using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Abstractions;

public interface IRoomRepository
{
    /// <summary>The rooms of the server and, for a teacher, their own rooms that were built.</summary>
    Task<List<Room>> GetPublishedAsync(Guid? viewerId = null);
    Task<Room?> GetPublishedBySlugAsync(string slug, Guid? viewerId = null);
    Task<Room?> GetByIdAsync(Guid id);
    Task<List<Room>> GetByOwnerAsync(Guid teacherId);
    Task<List<Room>> GetBuildingAsync();

    /// <summary>Every room that comes with the server, published or not (used by the catalogue sync).</summary>
    Task<List<Room>> GetAllAsync();

    Task<List<string>> GetStarredSlugsAsync(Guid userId);

    /// <summary>Saved at once. A second star for the same room changes nothing.</summary>
    Task StarAsync(Guid userId, Guid roomId);
    Task UnstarAsync(Guid userId, Guid roomId);

    void Add(Room room);
    void Remove(Room room);
    Task SaveChangesAsync();
}
