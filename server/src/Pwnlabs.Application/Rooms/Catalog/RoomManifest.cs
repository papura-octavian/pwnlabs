using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Rooms.Catalog;

/// <summary>
/// What a room says about itself in the room.json of its package.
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
    bool NeedsKali = false,
    string? Topic = null,
    int? UsualMemoryMb = null,
    int Version = 1,
    string? AiModel = null,
    IReadOnlyList<int>? Ports = null,
    bool NeedsRoot = false,
    bool HiddenFlags = false
);

/// <summary>
/// One flag of the room. <see cref="Key"/> names it (the container gets it as
/// PWNLABS_FLAG_&lt;KEY&gt;); title and hint are shown on the room page.
/// With hiddenFlags students see only how many flags there are, so a flag has no hint, and they get its title when they find it.
/// </summary>
public record RoomFlagManifest(string Key, string Title, string? Hint = null);

/// <summary>An account the player is given inside the room, shown in the room brief.</summary>
public record RoomAccount(string Username, string Password);

/// <summary>An extra container of the room. The main container reaches it by <see cref="Name"/>
/// on a private network; it has no published port and no internet access.</summary>
/// <param name="Behind">Name of the companion that reaches it instead of the main container, for a room
/// where the player goes from one machine to the next.</param>
/// <param name="Flags">Keys of the room's flags that this machine gets instead of the main container.</param>
/// <param name="NeedsRoot">Root, sudo and SUID work inside this machine.</param>
/// <param name="MemoryMb">For a machine that needs more than the usual memory, up to Labs:MaxCompanionMemoryMb.</param>
public record RoomCompanionManifest(string Name, string Image, string? Behind = null, IReadOnlyList<string>? Flags = null, int? MemoryMb = null,
    bool NeedsRoot = false);
