using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Abstractions;

public interface IGroupRepository
{
    void Add(Group group);
    void Remove(Group group);
    void AddStudent(User student);
    void RemoveStudent(User student);

    /// <summary>The teacher's groups with their students, by name.</summary>
    Task<List<Group>> GetByTeacherAsync(Guid teacherId);

    /// <summary>One group with its students; null when it does not exist or belongs to another teacher.</summary>
    Task<Group?> GetAsync(Guid teacherId, Guid groupId);
    Task<bool> ClassCodeExistsAsync(string classCode);

    /// <summary>Normalized usernames of all the teacher's students, in every group.</summary>
    Task<HashSet<string>> GetStudentUsernamesAsync(Guid teacherId);
    Task SaveChangesAsync();
}
