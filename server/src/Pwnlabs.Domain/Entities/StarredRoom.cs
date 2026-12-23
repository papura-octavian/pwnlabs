namespace Pwnlabs.Domain.Entities;

/// <summary>A room a teacher likes, to find it again quickly.</summary>
public class StarredRoom
{
    public required Guid UserId { get; set; }
    public User? User { get; set; }
    public required Guid RoomId { get; set; }
    public Room? Room { get; set; }
}
