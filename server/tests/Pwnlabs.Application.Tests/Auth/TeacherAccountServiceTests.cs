using Microsoft.Extensions.Options;
using NSubstitute;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Auth;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Server;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Tests.Auth;

public class TeacherAccountServiceTests
{
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IInvitationRepository _invitations = Substitute.For<IInvitationRepository>();
    private readonly IRefreshTokenRepository _refreshTokens = Substitute.For<IRefreshTokenRepository>();
    private readonly ITokenService _tokens = Substitute.For<ITokenService>();
    private readonly IPasswordHasher _passwords = Substitute.For<IPasswordHasher>();
    private readonly User _owner = Teacher("maria", isOwner: true);
    private readonly User _andrei = Teacher("andrei");
    private readonly TeacherAccountService _sut;

    public TeacherAccountServiceTests()
    {
        _users.GetOwnerAsync().Returns(_owner);
        _users.GetTeacherAsync(_andrei.Id).Returns(_andrei);
        _users.GetTeachersAsync().Returns([_andrei, _owner]);
        _invitations.GetAllAsync(Arg.Any<DateTime>()).Returns([]);
        _tokens.HashToken(Arg.Any<string>()).Returns(call => $"hash of {call.Arg<string>()}");
        _passwords.Hash(Arg.Any<string>()).Returns(call => $"hash of {call.Arg<string>()}");
        _sut = new TeacherAccountService(_users, _invitations, _refreshTokens, _tokens, _passwords, Options.Create(new ServerOptions { InvitationDays = 7 }));
    }

    [Fact]
    public async Task Everything_IsRefusedToAnotherTeacher()
    {
        var other = _andrei.Id;
        Func<Task>[] actions =
        [
            () => _sut.GetAsync(other),
            () => _sut.InviteAsync(other, new InvitationRequest { Name = "Radu" }),
            () => _sut.CancelInvitationAsync(other, Guid.NewGuid()),
            () => _sut.CloseAsync(other, _owner.Id),
            () => _sut.OpenAsync(other, other),
            () => _sut.MakeOwnerAsync(other, other)
        ];

        foreach (var action in actions) await Assert.ThrowsAsync<ForbiddenException>(action);

        _invitations.DidNotReceive().Add(Arg.Any<Invitation>());
        await _users.DidNotReceive().SaveChangesAsync();
        await _users.DidNotReceive().MoveOwnerAsync(Arg.Any<Guid>(), Arg.Any<Guid>());
    }

    [Fact]
    public async Task NewPassword_WithoutAnEmail_IsForTheOwner()
    {
        var made = await _sut.NewPasswordAsync(null);

        Assert.Equal("maria", made.Name);
        Assert.Equal(($"hash of {made.Password}", true), (_owner.PasswordHash, _owner.MustChangePassword));
        // Saved before the old sessions end.
        Received.InOrder(() =>
        {
            _users.SaveChangesAsync();
            _refreshTokens.RevokeAllForUserAsync(_owner.Id);
        });
    }

    [Fact]
    public async Task NewPassword_FindsATeacherByEmail()
    {
        _users.GetByEmailAsync("andrei@example.test").Returns(_andrei);

        Assert.Equal("andrei", (await _sut.NewPasswordAsync(" Andrei@Example.test ")).Name);
        Assert.True(_andrei.MustChangePassword);
        Assert.False(_owner.MustChangePassword);
    }

    [Fact]
    public async Task NewPassword_ThatNobodyCouldUse_IsNotMade()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.NewPasswordAsync("nobody@example.test"));

        _andrei.ClosedAt = DateTime.UtcNow;
        _users.GetByEmailAsync("andrei@example.test").Returns(_andrei);
        await Assert.ThrowsAsync<ConflictException>(() => _sut.NewPasswordAsync("andrei@example.test"));

        _users.GetOwnerAsync().Returns((User?)null);
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.NewPasswordAsync(null));
        await _users.DidNotReceive().SaveChangesAsync();
    }

    [Fact]
    public async Task Get_ShowsTheOwnerFirst() =>
        Assert.Equal(["maria", "andrei"], (await _sut.GetAsync(_owner.Id)).Teachers.Select(t => t.Name));

    [Fact]
    public async Task Invite_KeepsOnlyTheHashOfTheLink()
    {
        Invitation? saved = null;
        _invitations.Add(Arg.Do<Invitation>(i => saved = i));

        var made = await _sut.InviteAsync(_owner.Id, new InvitationRequest { Name = " Radu Marin " });

        Assert.Equal(("Radu Marin", $"hash of {made.Token}"), (saved!.Name, saved.TokenHash));
        Assert.InRange(made.ExpiresAt, DateTime.UtcNow.AddDays(6.9), DateTime.UtcNow.AddDays(7.1));
    }

    [Fact]
    public async Task Close_SignsTheTeacherOut_AndOpenGivesTheAccountBack()
    {
        await _sut.CloseAsync(_owner.Id, _andrei.Id);
        Assert.NotNull(_andrei.ClosedAt);
        await _refreshTokens.Received(1).RevokeAllForUserAsync(_andrei.Id);

        await _sut.OpenAsync(_owner.Id, _andrei.Id);
        Assert.Null(_andrei.ClosedAt);
    }

    [Fact]
    public async Task Close_TheOwner_IsRefused()
    {
        await Assert.ThrowsAsync<ConflictException>(() => _sut.CloseAsync(_owner.Id, _owner.Id));
        Assert.Null(_owner.ClosedAt);
    }

    [Fact]
    public async Task Close_AStudent_IsNotFound() =>
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.CloseAsync(_owner.Id, Guid.NewGuid()));

    [Fact]
    public async Task MakeOwner_OnlyATeacherWhoCanSignIn()
    {
        _andrei.ClosedAt = DateTime.UtcNow;
        await Assert.ThrowsAsync<ConflictException>(() => _sut.MakeOwnerAsync(_owner.Id, _andrei.Id));

        _andrei.ClosedAt = null;
        await _sut.MakeOwnerAsync(_owner.Id, _andrei.Id);
        await _users.Received(1).MoveOwnerAsync(_owner.Id, _andrei.Id);
    }

    private static User Teacher(string name, bool isOwner = false) =>
        new() { Username = name, NormalizedUsername = name, PasswordHash = "h", IsOwner = isOwner };
}
