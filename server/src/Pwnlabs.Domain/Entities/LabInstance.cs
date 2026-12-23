using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Domain.Entities;

public class LabInstance
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required Guid UserId { get; set; } 
    public User? User { get; set; }
    public required string ContainerId { get; set; }
    public required string Image { get; set; }
    // The port students connect to, and the local port the platform forwards it to.
    public int HostPort { get; set; }
    public int ContainerPort { get; set; }
    public LabStatus Status { get; set; } = LabStatus.Running;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public required DateTime ExpiresAt { get; set; }
    public DateTime? StoppedAt { get; set; }

    // One generated value per room flag (only the hashes are stored).
    public List<LabFlag> Flags { get; set; } = [];

    // Room relation
    public required Guid RoomId { get; set; }
    public Room? Room { get; set; }
}
