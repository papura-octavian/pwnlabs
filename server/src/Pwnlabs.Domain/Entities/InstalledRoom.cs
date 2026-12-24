namespace Pwnlabs.Domain.Entities;

/// <summary>A room of the store that a teacher installed. The server keeps one copy of the room for everybody;
/// this row says who sees it.</summary>
public class InstalledRoom
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required Guid TeacherId { get; set; }
    public required Guid RoomId { get; set; }
    public Room? Room { get; set; }

    // The newer version that is being built. Until it passes, the teacher works with RoomId.
    public Guid? NextRoomId { get; set; }
    public Room? Next { get; set; }
    public DateTime InstalledAt { get; set; } = DateTime.UtcNow;
}
