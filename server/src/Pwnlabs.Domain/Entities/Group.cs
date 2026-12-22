namespace Pwnlabs.Domain.Entities;

/// <summary>A class of one teacher. Its students sign in with the class code.</summary>
public class Group
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Name { get; set; }
    public required string ClassCode { get; set; }
    public required Guid TeacherId { get; set; }
    public User? Teacher { get; set; }
    public List<User> Students { get; set; } = [];
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
