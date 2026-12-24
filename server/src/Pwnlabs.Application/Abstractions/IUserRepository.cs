using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Abstractions;

public interface IUserRepository
{
    Task<bool> ExistsByEmailAsync(string email);
    Task<bool> ExistsByUsernameAsync(string normalizedUsername);

    /// <summary>Saves the user, and an invitation that was removed for it, together or not at all.</summary>
    Task AddAsync(User user);
    Task<User?> GetByEmailAsync(string email);
    Task<User?> GetByIdAsync(Guid id);
    Task<User?> GetStudentAsync(string classCode, string normalizedUsername);
    Task<User?> GetOwnerAsync();
    Task<User?> GetTeacherAsync(Guid id);
    Task<List<User>> GetTeachersAsync();

    /// <summary>Saved at once.</summary>
    Task MoveOwnerAsync(Guid fromId, Guid toId);
    Task SaveChangesAsync();
}