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

    // Students only: the name from the class list, the teacher who made the account and the group.
    public string? FullName { get; set; }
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