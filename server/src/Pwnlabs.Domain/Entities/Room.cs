using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Domain.Entities;

public class Room
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Slug { get; set; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public RoomCategory Category { get; set; }
    // What the room is about inside its category, for example "SQL injection". It gives the weakness away,
    // so teachers see it and students do not.
    public string? Topic { get; set; }
    public RoomDifficulty Difficulty { get; set; }
    public int Points { get; set; }
    public required string Image { get; set; }
    public int ContainerPort { get; set; }

    // For a room that is scanned like a real machine: the ports Kali sees, under their own numbers. Empty for a
    // room with only a website, which Kali sees on port 80.
    public List<int> Ports { get; set; } = [];
    public bool IsPublished { get; set; }

    // The account the player is given inside the room (part of the brief), if the room has one.
    public string? StartingUsername { get; set; }
    public string? StartingPassword { get; set; }

    // The flags hidden in the room. The room is completed when a user has found all of them.
    public List<RoomFlag> Flags { get; set; } = [];

    // Students see only how many flags there are, and the title of one when they find it. There are no hints.
    public bool HiddenFlags { get; set; }

    // Extra containers started next to the main one. They never get the flags.
    public List<RoomCompanion> Companions { get; set; } = [];

    // True when the room talks to a language model; its main container then gets the model's address.
    public bool UsesAi { get; set; }

    // The model it was tested with, for example "qwen3.5:9b"; null when room.json does not say. Then it uses Labs:AiModel.
    public string? AiModel { get; set; }

    // 2 for a duel: two students share one lab, each through a port of their own.
    public int Players { get; set; } = 1;

    // True when the room cannot be solved with a browser alone, only with the tools of a Kali machine.
    public bool NeedsKali { get; set; }

    // Its main container may have root and programs that give it (sudo, SUID), only inside itself.
    // Every other lab runs without any special rights.
    public bool NeedsRoot { get; set; }

    // Memory one lab of this room really uses, as measured by tools/check.py --measure of pwnlabs-rooms; null when nobody
    // measured it. The limits of the containers are much higher and come from the configuration.
    public int? UsualMemoryMb { get; set; }

    // The version in room.json. The store offers an update when it has a higher one.
    public int Version { get; set; } = 1;

    // The teacher who made the room; null for the rooms of the store, which belong to nobody and which a teacher
    // sees after installing them (InstalledRoom).
    public Guid? OwnerId { get; set; }

    // The slug in the package, when this server built the room from one. Slug itself can get an ending, to stay
    // unique.
    public string? StoreSlug { get; set; }

    /// <summary>The name of the room in the store, the same for all its versions.</summary>
    public string CatalogSlug => StoreSlug ?? Slug;

    public RoomBuildStatus BuildStatus { get; set; } = RoomBuildStatus.Ready;
    public string? BuildLog { get; set; }
    public RoomVerification Verification { get; set; } = RoomVerification.NotTested;

    // Image that runs solve.py; null when the room has none.
    public string? SolverImage { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}