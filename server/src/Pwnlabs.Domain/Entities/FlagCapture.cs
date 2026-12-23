namespace Pwnlabs.Domain.Entities;

/// <summary>
/// A user found one flag of a room. It belongs to the user, not to the lab, so the
/// progress stays when the lab stops. At most one row per (user, room flag).
/// </summary>
public class FlagCapture
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required Guid UserId { get; set; }
    public User? User { get; set; }
    // The class session it belongs to; null when a teacher tries a room.
    public Guid? SessionId { get; set; }
    public Session? Session { get; set; }
    public required Guid RoomFlagId { get; set; }
    public RoomFlag? RoomFlag { get; set; }
    public DateTime CapturedAt { get; set; } = DateTime.UtcNow;
}
