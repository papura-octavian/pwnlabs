using Microsoft.EntityFrameworkCore;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Infrastructure.Persistence.Repositories;

public class UserRepository : IUserRepository
{
    private readonly PwnlabsDbContext _db;

    public UserRepository(PwnlabsDbContext db)
    {
        _db = db;
    }

    public async Task<bool> ExistsByEmailAsync(string email)
    {
        return await _db.Users.AnyAsync(u => u.Email == email);
    }

    public async Task<bool> ExistsByUsernameAsync(string normalizedUsername)
    {
        return await _db.Users.AnyAsync(u => u.TeacherId == null && u.NormalizedUsername == normalizedUsername);
    }

    public async Task<User?> GetByEmailAsync(string email)
    {
        return  await _db.Users.FirstOrDefaultAsync(u => u.Email == email);
    }

    public Task<User?> GetByIdAsync(Guid id) => _db.Users.FirstOrDefaultAsync(u => u.Id == id);

    public Task<User?> GetStudentAsync(string classCode, string normalizedUsername) =>
        _db.Users.FirstOrDefaultAsync(u => u.Group!.ClassCode == classCode && u.NormalizedUsername == normalizedUsername);

    public Task<bool> AnyAsync() => _db.Users.AnyAsync();

    public Task SaveChangesAsync() => _db.SaveChangesAsync();

    public async Task AddAsync(User user)
    {
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
    }

}