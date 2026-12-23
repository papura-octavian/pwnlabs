using NSubstitute;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Groups;
using Pwnlabs.Application.Labs;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Tests.Groups;

public class GroupServiceTests
{
    private readonly IGroupRepository _groups = Substitute.For<IGroupRepository>();
    private readonly IPasswordHasher _hasher = Substitute.For<IPasswordHasher>();
    private readonly IRefreshTokenRepository _refreshTokens = Substitute.For<IRefreshTokenRepository>();
    private readonly ILabService _labs = Substitute.For<ILabService>();
    private readonly GroupService _sut;
    private readonly Guid _teacherId = Guid.NewGuid();

    public GroupServiceTests()
    {
        _groups.GetStudentUsernamesAsync(Arg.Any<Guid>()).Returns([]);
        _hasher.Hash(Arg.Any<string>()).Returns(call => "hash:" + call.Arg<string>());
        _sut = new GroupService(_groups, _hasher, _refreshTokens, _labs);
    }

    [Theory]
    [InlineData("Popescu Ion", "popescu.ion")]
    [InlineData("  Popescu   Ion Andrei ", "popescu.ion")]
    [InlineData("Ștefănescu Mălina-Ioana", "stefanescu.malinaioana")]
    [InlineData("Cher", "cher")]
    [InlineData("李", "student")]
    public void NewUsername_FromTheClassList(string fullName, string expected) =>
        Assert.Equal(expected, StudentAccounts.NewUsername(fullName, new HashSet<string>()));

    [Fact]
    public void NewClassCode_LooksLikeACode() => Assert.Matches("^[2-9A-HJ-NP-Z]{3}-[2-9A-HJ-NP-Z]{3}$", StudentAccounts.NewClassCode());

    [Fact]
    public async Task AddStudentsAsync_SameNameTwice_GetsDifferentUsernames()
    {
        var group = GivenGroup();
        _groups.GetStudentUsernamesAsync(_teacherId).Returns(["popescu.ion"]);

        var created = await _sut.AddStudentsAsync(_teacherId, group.Id, ["Popescu Ion", "Popescu Ion", " "]);

        Assert.Equal(["popescu.ion2", "popescu.ion3"], created.Select(c => c.Username));
    }

    [Fact]
    public async Task AddStudentsAsync_StoresOnlyTheHash_AndAsksForANewPassword()
    {
        var group = GivenGroup();
        User? saved = null;
        _groups.AddStudent(Arg.Do<User>(u => saved = u));

        var created = Assert.Single(await _sut.AddStudentsAsync(_teacherId, group.Id, ["Popescu Ion"]));

        Assert.Equal("hash:" + created.Password, saved!.PasswordHash);
        Assert.True(saved.MustChangePassword);
        Assert.Equal(UserRole.Student, saved.Role);
        Assert.Equal((_teacherId, group.Id), (saved.TeacherId!.Value, saved.GroupId!.Value));
    }

    [Fact]
    public async Task EveryAction_OnAGroupOfAnotherTeacher_IsNotFound()
    {
        var group = GivenGroup();
        var other = Guid.NewGuid();
        var student = group.Students[0].Id;

        await Assert.ThrowsAsync<NotFoundException>(() => _sut.GetAsync(other, group.Id));
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.RenameAsync(other, group.Id, "x"));
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.DeleteAsync(other, group.Id));
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.AddStudentsAsync(other, group.Id, ["A B"]));
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.ResetPasswordAsync(other, group.Id, student));
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.RemoveStudentAsync(other, group.Id, student));
        await _groups.DidNotReceive().SaveChangesAsync();
    }

    [Fact]
    public async Task ResetPasswordAsync_SignsTheStudentOut()
    {
        var group = GivenGroup();
        var student = group.Students[0];

        var created = await _sut.ResetPasswordAsync(_teacherId, group.Id, student.Id);

        Assert.Equal("hash:" + created.Password, student.PasswordHash);
        Assert.True(student.MustChangePassword);
        await _refreshTokens.Received(1).RevokeAllForUserAsync(student.Id);
    }

    [Fact]
    public async Task DeleteAsync_StopsTheLabsOfTheStudentsFirst()
    {
        var group = GivenGroup();

        await _sut.DeleteAsync(_teacherId, group.Id);

        Received.InOrder(() =>
        {
            _labs.StopAllAsync(group.Students[0].Id);
            _groups.Remove(group);
            _groups.SaveChangesAsync();
        });
    }

    private Group GivenGroup()
    {
        var group = new Group { Name = "12B", ClassCode = "K7X-9QM", TeacherId = _teacherId };
        group.Students.Add(new User { Username = "ana.pop", NormalizedUsername = "ana.pop", PasswordHash = "old", Role = UserRole.Student });
        _groups.GetAsync(_teacherId, group.Id).Returns(group);
        return group;
    }
}
