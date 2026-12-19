namespace Pwnlabs.Domain.Entities;

/// <summary>
/// One of the flags hidden in a room, as declared in its room.json. Every lab of the room
/// gets its own value for each flag; this row only describes the flag (no secret here).
/// </summary>
public class RoomFlag
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required Guid RoomId { get; set; }
    public Room? Room { get; set; }

    // Short id from the manifest, unique per room. The container receives the flag as
    // PWNLABS_FLAG_<KEY in upper case>.
    public required string Key { get; set; }
    public required string Title { get; set; }

    // A subtle clue shown on the room page.
    public required string Hint { get; set; }

    // Position in the manifest, so the room page lists the flags in that order.
    public int Order { get; set; }
}
