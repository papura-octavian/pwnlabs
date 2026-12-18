using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Rooms.Catalog;

/// <summary>
/// The metadata of one room, as described by the room itself (rooms/&lt;slug&gt;/room.json).
/// Rooms are matched to database rows by <see cref="Slug"/>.
/// </summary>
public record RoomManifest(
    string Slug,
    string Title,
    string Description,
    RoomCategory Category,
    RoomDifficulty Difficulty,
    int Points,
    string Image,
    int ContainerPort,
    bool IsPublished,
    RoomAccount? StartingAccount = null
);

/// <summary>An account the player is given inside the room, shown in the room brief.</summary>
public record RoomAccount(string Username, string Password);
