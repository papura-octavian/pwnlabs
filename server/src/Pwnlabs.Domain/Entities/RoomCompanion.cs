namespace Pwnlabs.Domain.Entities;

/// <summary>
/// An extra container a room needs next to its main one (for example the one that runs the
/// player's code, or the next machine to break into). The machine in front of it reaches it by
/// <see cref="Name"/> on a private network.
/// </summary>
public class RoomCompanion
{
    public required string Name { get; set; }
    public required string Image { get; set; }

    /// <summary>The companion in front of this one; null when that is the main container.</summary>
    public string? Behind { get; set; }

    /// <summary>Keys of the flags this machine holds instead of the main container.</summary>
    public List<string> Flags { get; set; } = [];

    /// <summary>For a machine that needs more memory than a lab gets, such as one with a real browser.</summary>
    public int? MemoryMb { get; set; }

    /// <summary>The same as <see cref="Room.NeedsRoot"/>, for this machine alone.</summary>
    public bool NeedsRoot { get; set; }
}
