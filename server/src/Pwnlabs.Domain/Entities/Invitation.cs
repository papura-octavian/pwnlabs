namespace Pwnlabs.Domain.Entities;

/// <summary>A link that creates one teacher account. It is deleted when it is used.</summary>
public class Invitation
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    // Whom the owner sent it to; the new account gets this name.
    public required string Name { get; set; }
    public required string TokenHash { get; set; }
    public required DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
