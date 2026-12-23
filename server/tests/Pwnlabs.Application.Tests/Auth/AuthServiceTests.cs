using Microsoft.Extensions.Options;
using NSubstitute;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Auth;
using Pwnlabs.Application.Auth.Dtos;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Tests.Auth;

public class AuthServiceTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
    private readonly IRefreshTokenRepository _refreshTokenRepository = Substitute.For<IRefreshTokenRepository>();
    private readonly FeatureOptions _features = new();
    private readonly ISessionRepository _sessions = Substitute.For<ISessionRepository>();
    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        _sut = new AuthService(_userRepository, _passwordHasher, _tokenService, _refreshTokenRepository, Options.Create(_features), _sessions);
    }

    // ---------- RegisterAsync ----------

    [Fact]
    public async Task RegisterAsync_EmailAlreadyExists_ThrowsConflictException()
    {
        // Arrange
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
    public async Task RegisterAsync_RegistrationClosed_OnlyTheFirstAccountIsAllowed()
    {
        _features.PublicRegistration = false;
        var request = new RegisterRequest { Username = "alice", Email = "alice@example.com", Password = "CorrectHorse123" };

        await _sut.RegisterAsync(request);
        _userRepository.AnyAsync().Returns(true);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.RegisterAsync(request));
        await _userRepository.Received(1).AddAsync(Arg.Any<User>());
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