namespace Pwnlabs.Domain.Entities;

/// <summary>The running Kali desktop of a student, or of a teacher who tries a room. The row is deleted when it stops.</summary>
public class Desktop
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required Guid UserId { get; set; }
    public User? User { get; set; }
    // Null for a teacher, who tries the rooms outside any session.
    public Guid? SessionId { get; set; }
    public Session? Session { get; set; }

    // Ports on this machine: one to work, one that only shows the screen. 0 while it starts.
    public int ScreenPort { get; set; }
    public int WatchPort { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
