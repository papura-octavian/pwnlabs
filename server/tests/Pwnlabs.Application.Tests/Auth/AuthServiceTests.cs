using Microsoft.Extensions.Options;
using NSubstitute;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Auth;
using Pwnlabs.Application.Auth.Dtos;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Tests.Auth;

public class AuthServiceTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
    private readonly IRefreshTokenRepository _refreshTokenRepository = Substitute.For<IRefreshTokenRepository>();
    private readonly FeatureOptions _features = new();
    private readonly ISessionRepository _sessions = Substitute.For<ISessionRepository>();
    private readonly IInvitationRepository _invitations = Substitute.For<IInvitationRepository>();
    private readonly OwnerSetup _ownerSetup = new();
    private readonly ISessionNotifier _notifier = Substitute.For<ISessionNotifier>();
    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        _sut = new AuthService(_userRepository, _passwordHasher, _tokenService, _refreshTokenRepository, Options.Create(_features), _sessions, _invitations, _ownerSetup, Options.Create(new SignInOptions()), _notifier);
    }

    // ---------- RegisterAsync ----------

    [Fact]
    public async Task RegisterAsync_EmailAlreadyExists_ThrowsConflictException()
    {
        // Arrange
        GivenOwner();
        _features.PublicRegistration = true;
        var request = new RegisterRequest
        {
            Username = "alice",
            Email = "alice@example.com",
            Password = "CorrectHorse123"
        };
        _userRepository.ExistsByEmailAsync("alice@example.com").Returns(true);

        // Act + Assert
        await Assert.ThrowsAsync<ConflictException>(() => _sut.RegisterAsync(request));

        await _userRepository.DidNotReceive().AddAsync(Arg.Any<User>());
    }

    [Fact]
    public async Task RegisterAsync_NewInstallation_OnlyItsLinkMakesTheOwner()
    {
        // Even an open server is not given to its first visitor.
        _features.PublicRegistration = true;

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.RegisterAsync(Alice()));
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.RegisterAsync(Alice(InvitationTokens.New())));
        await _sut.RegisterAsync(Alice(_ownerSetup.Token));

        await _userRepository.Received(1).AddAsync(Arg.Is<User>(u => u.IsOwner));
    }

    [Fact]
    public async Task RegisterAsync_LinkOfTheInstallation_WorksOnce()
    {
        GivenOwner();
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.RegisterAsync(Alice(_ownerSetup.Token)));
        await _userRepository.DidNotReceive().AddAsync(Arg.Any<User>());
    }

    [Fact]
    public async Task RegisterAsync_ClosedServer_NeedsAnInvitation()
    {
        GivenOwner();
        var invitation = GivenInvitation("h7kq-29xw-m4tz-c8rn");

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.RegisterAsync(Alice()));
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.RegisterAsync(Alice("aaaa-aaaa-aaaa-aaaa")));
        await _sut.RegisterAsync(Alice(" H7KQ-29xw-m4tz-c8rn"));

        _invitations.Received(1).Remove(invitation);
        await _userRepository.Received(1).AddAsync(Arg.Is<User>(u => !u.IsOwner && u.FullName == "Alice Pop"));
    }

    [Fact]
    public async Task GetInvitationAsync_SaysWhomItIsForAndWhoSentIt()
    {
        GivenOwner();
        GivenInvitation("h7kq-29xw-m4tz-c8rn");

        Assert.Equal(new InvitationResponse(false, "Alice Pop", "maria"), await _sut.GetInvitationAsync("h7kq-29xw-m4tz-c8rn"));
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.GetInvitationAsync(_ownerSetup.Token));
    }

    // ---------- Closed accounts ----------

    [Fact]
    public async Task ClosedAccount_CannotSignInOrStaySignedIn()
    {
        var user = new User { Username = "ion", NormalizedUsername = "ion", Email = "ion@example.com", PasswordHash = "h", ClosedAt = DateTime.UtcNow };
        _userRepository.GetByEmailAsync("ion@example.com").Returns(user);
        _passwordHasher.Verify("right password", "h").Returns(true);
        _tokenService.HashToken("cookie").Returns("cookie-hash");
        _refreshTokenRepository.GetByHashAsync("cookie-hash")
            .Returns(new RefreshToken { UserId = user.Id, User = user, TokenHash = "cookie-hash", ExpiresAt = DateTime.UtcNow.AddDays(1) });

        var right = await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.LoginAsync(new LoginRequest { Email = "ion@example.com", Password = "right password" }));
        var wrong = await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.LoginAsync(new LoginRequest { Email = "ion@example.com", Password = "wrong password" }));
        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.RefreshAsync("cookie"));

        Assert.Contains("closed", right.Message);
        Assert.DoesNotContain("closed", wrong.Message);
        _tokenService.DidNotReceive().CreateAccessToken(Arg.Any<User>());
    }

    private static RegisterRequest Alice(string? invitation = null) =>
        new() { Username = "alice", Email = "alice@example.com", Password = "CorrectHorse123", Invitation = invitation };

    private void GivenOwner() =>
        _userRepository.GetOwnerAsync().Returns(new User { Username = "maria", NormalizedUsername = "maria", PasswordHash = "h", IsOwner = true });

    private Invitation GivenInvitation(string token)
    {
        var invitation = new Invitation { Name = "Alice Pop", TokenHash = "hash", ExpiresAt = DateTime.UtcNow.AddDays(7) };
        _tokenService.HashToken(token).Returns("hash");
        _invitations.GetByHashAsync("hash", Arg.Any<DateTime>()).Returns(invitation);
        return invitation;
    }

    // ---------- ChangePasswordAsync ----------

    [Fact]
    public async Task ChangePasswordAsync_ReplacesThePasswordAndSignsOutEveryOtherDevice()
    {
        var user = new User { Username = "ana.pop", NormalizedUsername = "ana.pop", PasswordHash = "old", MustChangePassword = true };
        _userRepository.GetByIdAsync(user.Id).Returns(user);
        _passwordHasher.Verify("generated", "old").Returns(true);
        _passwordHasher.Hash("my own password").Returns("new");
        _tokenService.CreateAccessToken(user).Returns(new AuthResponse());
        _tokenService.GenerateRefreshToken().Returns(new RefreshTokenResult { Token = "t", TokenHash = "h", ExpiresAt = DateTime.UtcNow });

        await _sut.ChangePasswordAsync(user.Id, new ChangePasswordRequest { CurrentPassword = "generated", NewPassword = "my own password" });

        Assert.Equal("new", user.PasswordHash);
        Assert.False(user.MustChangePassword);
        await _refreshTokenRepository.Received(1).RevokeAllForUserAsync(user.Id);
    }

    [Fact]
    public async Task ChangePasswordAsync_WrongCurrentPassword_ChangesNothing()
    {
        var user = new User { Username = "ana.pop", NormalizedUsername = "ana.pop", PasswordHash = "old" };
        _userRepository.GetByIdAsync(user.Id).Returns(user);

        await Assert.ThrowsAsync<ConflictException>(() =>
            _sut.ChangePasswordAsync(user.Id, new ChangePasswordRequest { CurrentPassword = "guess", NewPassword = "my own password" }));

        Assert.Equal("old", user.PasswordHash);
    }

    // ---------- RefreshAsync ----------

    // Seconds since another tab exchanged the token; null when the user was signed out instead.
    private void GivenUsedToken(int? replacedSecondsAgo)
    {
        var user = new User { Username = "ana.pop", NormalizedUsername = "ana.pop", PasswordHash = "h" };
        var replaced = replacedSecondsAgo is { } seconds ? DateTime.UtcNow.AddSeconds(-seconds) : (DateTime?)null;
        _tokenService.HashToken("cookie").Returns("cookie-hash");
        _tokenService.CreateAccessToken(user).Returns(new AuthResponse());
        _tokenService.GenerateRefreshToken().Returns(new RefreshTokenResult { Token = "next", TokenHash = "h", ExpiresAt = DateTime.UtcNow });
        _refreshTokenRepository.GetByHashAsync("cookie-hash").Returns(new RefreshToken
        {
            UserId = user.Id, User = user, TokenHash = "cookie-hash", ExpiresAt = DateTime.UtcNow.AddDays(1),
            RevokedAt = replaced ?? DateTime.UtcNow, ReplacedAt = replaced
        });
    }

    [Fact]
    public async Task RefreshAsync_CookieJustExchangedByAnotherTab_StaysSignedIn()
    {
        GivenUsedToken(replacedSecondsAgo: 2);

        Assert.Equal("next", (await _sut.RefreshAsync("cookie")).RefreshToken);

        await _refreshTokenRepository.DidNotReceive().RevokeAllForUserAsync(Arg.Any<Guid>());
    }

    [Fact]
    public async Task RefreshAsync_OldCookie_SignsOutEveryDevice()
    {
        GivenUsedToken(replacedSecondsAgo: 11);

        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.RefreshAsync("cookie"));

        await _refreshTokenRepository.Received(1).RevokeAllForUserAsync(Arg.Any<Guid>());
    }

    [Fact]
    public async Task RefreshAsync_SignedOutDevice_IsRefusedAndLeavesTheOthersAlone()
    {
        GivenUsedToken(replacedSecondsAgo: null);

        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.RefreshAsync("cookie"));

        await _refreshTokenRepository.DidNotReceive().RevokeAllForUserAsync(Arg.Any<Guid>());
    }

    // ---------- StudentLoginAsync in an exam ----------

    private readonly StudentLoginRequest _anaSignsIn = new() { ClassCode = "ABC", Username = "ana.pop", Password = "right" };

    // Ana, whose exam opened 20 minutes ago. An access token lives 15.
    private (User Ana, Session Exam) GivenExam(bool signedInElsewhere)
    {
        var ana = new User { Username = "ana.pop", NormalizedUsername = "ana.pop", PasswordHash = "h", GroupId = Guid.NewGuid() };
        var exam = new Session { GroupId = ana.GroupId.Value, Name = "Exam", IsExam = true, Status = SessionStatus.Open, OpenedAt = DateTime.UtcNow.AddMinutes(-20) };
        _userRepository.GetStudentAsync("ABC", "ana.pop").Returns(ana);
        _passwordHasher.Verify("right", "h").Returns(true);
        _tokenService.AccessTokenLifetime.Returns(TimeSpan.FromMinutes(15));
        _tokenService.CreateAccessToken(ana).Returns(new AuthResponse());
        _tokenService.GenerateRefreshToken().Returns(new RefreshTokenResult { Token = "next", TokenHash = "h", ExpiresAt = DateTime.UtcNow });
        _sessions.GetOpenExamsAsync(ana.GroupId.Value).Returns([exam]);
        _refreshTokenRepository.IsSignedInAsync(ana.Id, exam.OpenedAt.Value.AddMinutes(-15)).Returns(signedInElsewhere);
        return (ana, exam);
    }

    private void GivenCookie(Guid userId, DateTime? revokedAt = null)
    {
        _tokenService.HashToken("cookie").Returns("cookie-hash");
        _refreshTokenRepository.GetByHashAsync("cookie-hash").Returns(new RefreshToken
        {
            UserId = userId, TokenHash = "cookie-hash", ExpiresAt = DateTime.UtcNow.AddDays(1), RevokedAt = revokedAt
        });
    }

    private void AssertTold(Session exam, int times)
    {
        _sessions.Received(times).AddEvent(Arg.Is<SessionEvent>(e => e.SessionId == exam.Id && e.Type == SessionEventType.OtherDevice));
        _notifier.Received(times).ChangedAsync(exam);
    }

    [Fact]
    public async Task StudentLoginAsync_SecondDeviceInAnExam_IsToldToTheTeacherAndEndsTheFirst()
    {
        var (ana, exam) = GivenExam(signedInElsewhere: true);

        await _sut.StudentLoginAsync(_anaSignsIn, null);

        AssertTold(exam, times: 1);
        await _refreshTokenRepository.Received(1).RevokeAllForUserAsync(ana.Id);
    }

    [Fact]
    public async Task StudentLoginAsync_FirstDeviceInAnExam_IsNothingToTell()
    {
        var (_, exam) = GivenExam(signedInElsewhere: false);

        await _sut.StudentLoginAsync(_anaSignsIn, null);

        AssertTold(exam, times: 0);
    }

    [Fact]
    public async Task StudentLoginAsync_AgainInTheSameBrowser_IsNotAnotherDevice()
    {
        var (ana, exam) = GivenExam(signedInElsewhere: true);
        GivenCookie(ana.Id);

        await _sut.StudentLoginAsync(_anaSignsIn, "cookie");

        AssertTold(exam, times: 0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StudentLoginAsync_CookieOfSomebodyElseOrSignedOut_IsAnotherDevice(bool ofSomebodyElse)
    {
        var (ana, exam) = GivenExam(signedInElsewhere: true);
        if (ofSomebodyElse) GivenCookie(Guid.NewGuid());
        else GivenCookie(ana.Id, revokedAt: DateTime.UtcNow);

        await _sut.StudentLoginAsync(_anaSignsIn, "cookie");

        AssertTold(exam, times: 1);
    }

    // ---------- LoginAsync ----------

    [Fact]
    public async Task LoginAsync_WrongPassword_ThrowsUnauthorizedException()
    {
        // Arrange
        var request = new LoginRequest
        {
            Email = "alice@example.com",
            Password = "IncorrectHorse123"
        };
        User user = new User
        {
            Username = "alice",
            NormalizedUsername = "alice".ToLowerInvariant(),
            Email = request.Email,
            PasswordHash = _passwordHasher.Hash(request.Password)
        };

        _userRepository.GetByEmailAsync(request.Email).Returns(user);
        _passwordHasher.Verify(request.Password, user.PasswordHash).Returns(false);

        // Act + Assert
        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.LoginAsync(request));
        _tokenService.DidNotReceive().CreateAccessToken(Arg.Any<User>());
    }
}