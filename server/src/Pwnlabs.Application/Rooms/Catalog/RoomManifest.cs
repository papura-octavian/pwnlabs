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
    IReadOnlyList<RoomFlagManifest> Flags,
    RoomAccount? StartingAccount = null,
    IReadOnlyList<RoomCompanionManifest>? Companions = null,
    bool UsesAi = false,
    int Players = 1,
    bool NeedsKali = false
);

/// <summary>
/// One flag of the room. <see cref="Key"/> names it (the container gets it as
/// PWNLABS_FLAG_&lt;KEY&gt;); title and hint are shown on the room page.
/// </summary>
public record RoomFlagManifest(string Key, string Title, string Hint);

/// <summary>An account the player is given inside the room, shown in the room brief.</summary>
public record RoomAccount(string Username, string Password);

/// <summary>An extra container of the room. The main container reaches it by <see cref="Name"/>
/// on a private network; it gets no flags, no published port and no internet access.</summary>
public record RoomCompanionManifest(string Name, string Image);
