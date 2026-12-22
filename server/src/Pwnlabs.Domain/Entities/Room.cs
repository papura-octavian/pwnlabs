using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Domain.Entities;

public class Room
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Slug { get; set; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public RoomCategory Category { get; set; }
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
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}