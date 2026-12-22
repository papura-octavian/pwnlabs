namespace Pwnlabs.Domain.Entities;

/// <summary>
/// An extra container a room needs next to its main one (for example the one that runs the
/// player's code). The main container reaches it by <see cref="Name"/> on a private network.
/// </summary>
public class RoomCompanion
{
    public required string Name { get; set; }
    public required string Image { get; set; }
}
