using Microsoft.EntityFrameworkCore;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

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

    public Task<User?> GetOwnerAsync() => _db.Users.FirstOrDefaultAsync(u => u.IsOwner);

    public Task<User?> GetTeacherAsync(Guid id) => _db.Users.FirstOrDefaultAsync(u => u.Id == id && u.Role == UserRole.Teacher);

    public Task<List<User>> GetTeachersAsync() => _db.Users.AsNoTracking().Where(u => u.Role == UserRole.Teacher).ToListAsync();

    // In this order, because the database never accepts two owners.
    public async Task MoveOwnerAsync(Guid fromId, Guid toId)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync();
        await _db.Users.Where(u => u.Id == fromId).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsOwner, false));
        await _db.Users.Where(u => u.Id == toId).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsOwner, true));
        await transaction.CommitAsync();
    }

    public Task SaveChangesAsync() => _db.SaveChangesAsync();

    public async Task AddAsync(User user)
    {
        _db.Users.Add(user);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ForbiddenException("This invitation was used a moment ago.");
        }
    }

}