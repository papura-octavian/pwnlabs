namespace Pwnlabs.Domain.Entities;

public class Solve
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required Guid UserId { get; set; }
    public User? User { get; set; }
    // The class session it belongs to; null when a teacher tries a room.
    public Guid? SessionId { get; set; }
    public Session? Session { get; set; }
    public required Guid RoomId { get; set; }
    public Room? Room { get; set; }
    public DateTime SolvedAt { get; set; } = DateTime.UtcNow;
}
