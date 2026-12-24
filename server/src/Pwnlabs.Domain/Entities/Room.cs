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
    public bool IsPublished { get; set; }

    // The account the player is given inside the room (part of the brief), if the room has one.
    public string? StartingUsername { get; set; }
    public string? StartingPassword { get; set; }

    // The flags hidden in the room. The room is completed when a user has found all of them.
    public List<RoomFlag> Flags { get; set; } = [];

    // Extra containers started next to the main one. They never get the flags.
    public List<RoomCompanion> Companions { get; set; } = [];

    // True when the room talks to a language model; its main container then gets the model's address.
    public bool UsesAi { get; set; }

    // 2 for a duel: two students share one lab, each through a port of their own.
    public int Players { get; set; } = 1;

    // True when the room cannot be solved with a browser alone, only with the tools of a Kali machine.
    public bool NeedsKali { get; set; }

    // Memory one lab of this room really uses, as measured by rooms/check-rooms.py --measure; null when nobody
    // measured it. The limits of the containers are much higher and come from the configuration.
    public int? UsualMemoryMb { get; set; }

    // Rooms added by a teacher; all of this is empty for the rooms that come with the server.
    public Guid? OwnerId { get; set; }

    // The slug in the package or the store. Slug itself gets a random ending, to stay unique.
    public string? StoreSlug { get; set; }
    public RoomBuildStatus BuildStatus { get; set; } = RoomBuildStatus.Ready;
    public string? BuildLog { get; set; }
    public RoomVerification Verification { get; set; } = RoomVerification.NotTested;

    // Image that runs solve.py; null when the room has none.
    public string? SolverImage { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}