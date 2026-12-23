using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Groups.Dtos;
using Pwnlabs.Application.Labs;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Groups;

public interface IGroupService
{
    Task<List<GroupSummary>> GetAllAsync(Guid teacherId);
    Task<GroupDetail> GetAsync(Guid teacherId, Guid groupId);
    Task<GroupDetail> CreateAsync(Guid teacherId, string name);
    Task RenameAsync(Guid teacherId, Guid groupId, string name);
    Task DeleteAsync(Guid teacherId, Guid groupId);
    Task<List<StudentCredentials>> AddStudentsAsync(Guid teacherId, Guid groupId, IEnumerable<string> names);
    Task<StudentCredentials> ResetPasswordAsync(Guid teacherId, Guid groupId, Guid studentId);
    Task RemoveStudentAsync(Guid teacherId, Guid groupId, Guid studentId);
}

/// <summary>
/// Every method takes the teacher's id and looks the group up together with it, so a group of
/// another teacher is "not found", the same answer as for a group that does not exist.
/// </summary>
public class GroupService(
    IGroupRepository groups,
    IPasswordHasher passwordHasher,
    IRefreshTokenRepository refreshTokens,
    ILabService labs) : IGroupService
{
    public async Task<List<GroupSummary>> GetAllAsync(Guid teacherId) =>
        (await groups.GetByTeacherAsync(teacherId))
            .Select(g => new GroupSummary(g.Id, g.Name, g.ClassCode, g.Students.Count)).ToList();

    public async Task<GroupDetail> GetAsync(Guid teacherId, Guid groupId) => ToDetail(await FindAsync(teacherId, groupId));

    public async Task<GroupDetail> CreateAsync(Guid teacherId, string name)
    {
        var classCode = StudentAccounts.NewClassCode();
        while (await groups.ClassCodeExistsAsync(classCode)) classCode = StudentAccounts.NewClassCode();

        var group = new Group { Name = name.Trim(), ClassCode = classCode, TeacherId = teacherId };
        groups.Add(group);
        await groups.SaveChangesAsync();

        return ToDetail(group);
    }

    public async Task RenameAsync(Guid teacherId, Guid groupId, string name)
    {
        var group = await FindAsync(teacherId, groupId);
        group.Name = name.Trim();
        await groups.SaveChangesAsync();
    }

    public async Task DeleteAsync(Guid teacherId, Guid groupId)
    {
        var group = await FindAsync(teacherId, groupId);

        // Before the rows disappear: afterwards nothing would know about the containers.
        foreach (var student in group.Students) await labs.StopAllAsync(student.Id);

        groups.Remove(group);
        await groups.SaveChangesAsync();
    }

    public async Task<List<StudentCredentials>> AddStudentsAsync(Guid teacherId, Guid groupId, IEnumerable<string> names)
    {
        var group = await FindAsync(teacherId, groupId);
        var taken = await groups.GetStudentUsernamesAsync(teacherId);
        var created = new List<StudentCredentials>();

        foreach (var name in names.Select(n => n.Trim()).Where(n => n.Length > 0))
        {
            var fullName = name.Length > 100 ? name[..100] : name;
            var username = StudentAccounts.NewUsername(fullName, taken);
            var password = StudentAccounts.NewPassword();
            taken.Add(username);

            var student = new User
            {
                FullName = fullName,
                Username = username,
                NormalizedUsername = username,
                PasswordHash = passwordHasher.Hash(password),
                Role = UserRole.Student,
                MustChangePassword = true,
                TeacherId = teacherId,
                GroupId = group.Id
            };

            groups.AddStudent(student);
            created.Add(new StudentCredentials(student.Id, fullName, username, password));
        }

        await groups.SaveChangesAsync();
        return created;
    }

    public async Task<StudentCredentials> ResetPasswordAsync(Guid teacherId, Guid groupId, Guid studentId)
    {
        var student = await FindStudentAsync(teacherId, groupId, studentId);
        var password = StudentAccounts.NewPassword();

        student.PasswordHash = passwordHasher.Hash(password);
        student.MustChangePassword = true;
        await groups.SaveChangesAsync();

        // Whoever is signed in with the old password is signed out.
        await refreshTokens.RevokeAllForUserAsync(student.Id);

        return new StudentCredentials(student.Id, student.FullName ?? student.Username, student.Username, password);
    }

    public async Task RemoveStudentAsync(Guid teacherId, Guid groupId, Guid studentId)
    {
        var student = await FindStudentAsync(teacherId, groupId, studentId);
        await labs.StopAllAsync(student.Id);
        groups.RemoveStudent(student);
        await groups.SaveChangesAsync();
    }

    private async Task<Group> FindAsync(Guid teacherId, Guid groupId) =>
        await groups.GetAsync(teacherId, groupId) ?? throw new NotFoundException("Group not found.");

    private async Task<User> FindStudentAsync(Guid teacherId, Guid groupId, Guid studentId) =>
        (await FindAsync(teacherId, groupId)).Students.FirstOrDefault(s => s.Id == studentId)
            ?? throw new NotFoundException("Student not found.");

    private static GroupDetail ToDetail(Group group) => new(group.Id, group.Name, group.ClassCode,
        group.Students.OrderBy(s => s.FullName)
            .Select(s => new StudentResponse(s.Id, s.FullName ?? s.Username, s.Username, !s.MustChangePassword, s.LastLoginAt))
            .ToList());
}
