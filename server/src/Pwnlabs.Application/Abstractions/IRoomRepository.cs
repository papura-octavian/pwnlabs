using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Server;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Abstractions;

/// <param name="Model">Null for the model of the configuration.</param>
public record RoomModelUse(string Room, string? Model);

public interface IRoomRepository
{
    /// <summary>The rooms a teacher can use: the ones they installed and their own, once they were built.</summary>
    Task<List<Room>> GetPublishedAsync(Guid? viewerId = null);
    Task<Room?> GetPublishedBySlugAsync(string slug, Guid? viewerId = null);
    Task<Room?> GetByIdAsync(Guid id);
    Task<List<Room>> GetByOwnerAsync(Guid teacherId);
    Task<List<Room>> GetBuildingAsync();

    /// <summary>What a teacher installed from the store, with the rooms.</summary>
    Task<List<InstalledRoom>> GetInstalledAsync(Guid teacherId);

    Task<InstalledRoom?> GetInstalledByIdAsync(Guid id);

    /// <summary>The installed rooms in which a new AI model is being tried.</summary>
    Task<List<InstalledRoom>> GetTestingModelAsync();

    /// <summary>If a room still waits for the test of this model, read again from the database.</summary>
    Task<bool> IsTestingAsync(Guid installedId, ChosenModel model);

    /// <summary>The AI model a teacher chose for a room; null when they did not. A session can still use an older version of
    /// the room, and the choice counts there too.</summary>
    Task<ChosenModel?> GetChosenModelAsync(Guid teacherId, Room room);

    /// <summary>The teachers who change to this version once it is built.</summary>
    Task<List<InstalledRoom>> GetWaitingForAsync(Guid roomId);

    /// <summary>All versions of a room of the store that this server knows, the newest first.</summary>
    Task<List<Room>> GetVersionsAsync(string catalogSlug);

    /// <summary>Rooms built from the store that nobody has installed and no lab or unfinished session needs.</summary>
    Task<List<Room>> GetUnusedAsync();

    /// <summary>The rooms that take the most memory for one student, the heaviest first. Only the measured ones, and each room
    /// once, however many versions of it are here.</summary>
    Task<List<HeavyRoom>> GetHeaviestRoomsAsync(int most);

    /// <summary>The rooms this server can start that talk to an AI model, and with which ones of the server: what the teachers chose, what
    /// they are trying, and the model of the room unless all of them chose another.</summary>
    Task<List<RoomModelUse>> GetModelUseAsync();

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
