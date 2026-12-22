using Microsoft.EntityFrameworkCore;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Infrastructure.Persistence.Repositories;

public class GroupRepository(PwnlabsDbContext db) : IGroupRepository
{
    public void Add(Group group) => db.Groups.Add(group);
    public void Remove(Group group) => db.Groups.Remove(group);
    public void AddStudent(User student) => db.Users.Add(student);
    public void RemoveStudent(User student) => db.Users.Remove(student);

    public Task<List<Group>> GetByTeacherAsync(Guid teacherId) =>
        db.Groups.Include(g => g.Students).Where(g => g.TeacherId == teacherId).OrderBy(g => g.Name).ToListAsync();

    public Task<Group?> GetAsync(Guid teacherId, Guid groupId) =>
        db.Groups.Include(g => g.Students).FirstOrDefaultAsync(g => g.Id == groupId && g.TeacherId == teacherId);

    public Task<bool> ClassCodeExistsAsync(string classCode) => db.Groups.AnyAsync(g => g.ClassCode == classCode);

    public Task<HashSet<string>> GetStudentUsernamesAsync(Guid teacherId) =>
        db.Users.Where(u => u.TeacherId == teacherId).Select(u => u.NormalizedUsername).ToHashSetAsync();

    public Task SaveChangesAsync() => db.SaveChangesAsync();
}
