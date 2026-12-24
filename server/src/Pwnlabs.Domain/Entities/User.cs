using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Domain.Entities;

public class User
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Username { get; set; }
    public required string NormalizedUsername { get; set; }

    // Teachers sign in with their email. Students have none: they use class code and username.
    public string? Email { get; set; }
    public required string PasswordHash { get; set; }
    public UserRole Role { get; set; } = UserRole.Teacher;

    // The one teacher who looks after the server: memory, teachers, AI models.
    public bool IsOwner { get; set; }

    // Teachers only: since when the owner closed the account. Nobody can sign in with it, and nothing is deleted.
    public DateTime? ClosedAt { get; set; }

    // The name from the class list, or the one on the invitation of a teacher.
    public string? FullName { get; set; }

    public string DisplayName => FullName ?? Username;

    // Students only: the teacher who made the account and the group.
    public Guid? TeacherId { get; set; }
    public Guid? GroupId { get; set; }
    public Group? Group { get; set; }

    // Null until the user picks one: the page then follows the device, light or dark.
    public UserTheme? Theme { get; set; }

    // True until the student replaces the generated password.
    public bool MustChangePassword { get; set; }
    public bool EmailConfirmed { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }
}