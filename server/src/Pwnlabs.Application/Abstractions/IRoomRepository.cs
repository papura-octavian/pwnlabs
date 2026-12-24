using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Abstractions;

public interface IRoomRepository
{
    /// <summary>The rooms a teacher can use: the ones they installed and their own, once they were built.</summary>
    Task<List<Room>> GetPublishedAsync(Guid? viewerId = null);
    Task<Room?> GetPublishedBySlugAsync(string slug, Guid? viewerId = null);
    Task<Room?> GetByIdAsync(Guid id);
    Task<List<Room>> GetByOwnerAsync(Guid teacherId);
    Task<List<Room>> GetBuildingAsync();

    /// <summary>Every room that belongs to nobody, published or not (used by the catalogue sync).</summary>
    Task<List<Room>> GetAllAsync();

    /// <summary>What a teacher installed from the store, with the rooms.</summary>
    Task<List<InstalledRoom>> GetInstalledAsync(Guid teacherId);

    /// <summary>The teachers who change to this version once it is built.</summary>
    Task<List<InstalledRoom>> GetWaitingForAsync(Guid roomId);

    /// <summary>All versions of a room of the store that this server knows, the newest first.</summary>
    Task<List<Room>> GetVersionsAsync(string catalogSlug);

    /// <summary>Rooms built from the store that nobody has installed and no lab or unfinished session needs.</summary>
    Task<List<Room>> GetUnusedAsync();

    void Add(InstalledRoom installed);
    void Remove(InstalledRoom installed);

    /// <summary>Saved at once. Does nothing when the first room has no star.</summary>
    Task MoveStarAsync(Guid userId, Guid fromRoomId, Guid toRoomId);

    Task<List<string>> GetStarredSlugsAsync(Guid userId);

    /// <summary>Saved at once. A second star for the same room changes nothing.</summary>
    Task StarAsync(Guid userId, Guid roomId);
    Task UnstarAsync(Guid userId, Guid roomId);

    void Add(Room room);
    void Remove(Room room);
    Task SaveChangesAsync();
}
