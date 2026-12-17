namespace Pwnlabs.Domain.Entities;

public class Solve
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required Guid UserId { get; set; }
    public User? User { get; set; }
    public required Guid RoomId { get; set; }
    public Room? Room { get; set; }
    public DateTime SolvedAt { get; set; } = DateTime.UtcNow;
}
