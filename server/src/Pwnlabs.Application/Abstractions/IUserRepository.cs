using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Abstractions;

public interface IUserRepository
{
    Task<bool> ExistsByEmailAsync(string email);
    Task<bool> ExistsByUsernameAsync(string normalizedUsername);
    Task AddAsync(User user);
    Task<User?> GetByEmailAsync(string email);
    Task<User?> GetByIdAsync(Guid id);
    Task<User?> GetStudentAsync(string classCode, string normalizedUsername);
    Task<bool> AnyAsync();
    Task SaveChangesAsync();
}