using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Auth.Dtos;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Auth;

public class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenService _tokenService;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly FeatureOptions _features;
    private readonly ISessionRepository _sessions;
    private readonly IInvitationRepository _invitations;
    private readonly OwnerSetup _ownerSetup;
    private readonly SignInOptions _signIn;
    private readonly ISessionNotifier _notifier;
    private const string InvitationIsOld = "This invitation no longer works.";

    public AuthService(
        IUserRepository userRepository,
        IPasswordHasher passwordHasher,
        ITokenService tokenService,
        IRefreshTokenRepository refreshTokenRepository,
        IOptions<FeatureOptions> features,
        ISessionRepository sessions,
        IInvitationRepository invitations,
        OwnerSetup ownerSetup,
        IOptions<SignInOptions> signIn,
        ISessionNotifier notifier
    )
    {
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _refreshTokenRepository = refreshTokenRepository;
        _features = features.Value;
        _sessions = sessions;
        _invitations = invitations;
        _ownerSetup = ownerSetup;
        _signIn = signIn.Value;
        _notifier = notifier;
    }

    // Before there is an owner, nobody can register without the link of the installation, or the first visitor
    // would get the server.
    public async Task<AuthOptionsResponse> GetOptionsAsync()
    {
        var hasOwner = await _userRepository.GetOwnerAsync() is not null;
        return new AuthOptionsResponse(hasOwner && _features.PublicRegistration, hasOwner);
    }

    public async Task<InvitationResponse> GetInvitationAsync(string token)
    {
        var owner = await _userRepository.GetOwnerAsync();
        if (IsForOwner(token, owner)) return new InvitationResponse(true, null, null);

        var invitation = await FindInvitationAsync(token) ?? throw new NotFoundException(InvitationIsOld);
        return new InvitationResponse(false, invitation.Name, owner?.DisplayName);
    }

    private bool IsForOwner(string token, User? owner) => owner is null && _ownerSetup.Matches(Clean(token));

    private Task<Invitation?> FindInvitationAsync(string token) =>
        _invitations.GetByHashAsync(_tokenService.HashToken(Clean(token)), DateTime.UtcNow);

    private static string Clean(string token) => token.Trim().ToLowerInvariant();

    public async Task<UserResponse> RegisterAsync(RegisterRequest request)
    {
        var isOwner = false;
        Invitation? invitation = null;
        if (request.Invitation is { } token)
        {
            isOwner = IsForOwner(token, await _userRepository.GetOwnerAsync());
            if (!isOwner) invitation = await FindInvitationAsync(token) ?? throw new ForbiddenException(InvitationIsOld);
        }
        else if (!(await GetOptionsAsync()).CanRegister)
        {
            throw new ForbiddenException("Teachers join this server with an invitation from its owner.");
        }

        var email = request.Email.Trim().ToLowerInvariant();
        var username = request.Username.Trim();
        var normalizedUsername = username.ToLowerInvariant();

        if (await _userRepository.ExistsByEmailAsync(email))
        {
            throw new ConflictException("Email is already registered.");
        }

        if (await _userRepository.ExistsByUsernameAsync(normalizedUsername))
        {
            throw new ConflictException("Username is already taken.");
        }

        var user = new User
        {
            Username = username,
            NormalizedUsername = normalizedUsername,
            Email = email,
            PasswordHash = _passwordHasher.Hash(request.Password),
            FullName = invitation?.Name,
            IsOwner = isOwner
        };

        if (invitation is not null) _invitations.Remove(invitation);
        await _userRepository.AddAsync(user);

        return new UserResponse
        {
            Id = user.Id,
            Username = user.Username,
            Email = user.Email,
            Role = user.Role.ToString(),
            CreatedAt = user.CreatedAt
        };
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _userRepository.GetByEmailAsync(email);

        return await SignInAsync(user, request.Password, "Invalid email or password.");
    }

    public async Task<AuthResult> StudentLoginAsync(StudentLoginRequest request, string? refreshToken)
    {
        var classCode = request.ClassCode.Trim().ToUpperInvariant();
        var username = request.Username.Trim().ToLowerInvariant();
        var user = await _userRepository.GetStudentAsync(classCode, username);

        return await SignInAsync(user, request.Password, "Invalid class code, username or password.", refreshToken);
    }

    public async Task<AuthResult> ChangePasswordAsync(Guid userId, ChangePasswordRequest request)
    {
        var user = await _userRepository.GetByIdAsync(userId) ?? throw new NotFoundException("Account not found.");

        if (!_passwordHasher.Verify(request.CurrentPassword, user.PasswordHash))
        {
            throw new ConflictException("The current password is not correct.");
        }

        if (request.NewPassword == request.CurrentPassword)
        {
            throw new ConflictException("Choose a password different from the current one.");
        }

        user.PasswordHash = _passwordHasher.Hash(request.NewPassword);
        user.MustChangePassword = false;

        // Signs out every other device; this one gets new tokens.
        await _refreshTokenRepository.RevokeAllForUserAsync(user.Id);
        return await IssueTokensAsync(user);
    }

    private async Task<AuthResult> SignInAsync(User? user, string password, string error, string? refreshToken = null)
    {
        if (user is null)
        {
            // The same work as for a real account, so the answer time does not tell which accounts exist.
            _passwordHasher.Hash(password);
            throw new UnauthorizedException(error);
        }

        if (!_passwordHasher.Verify(password, user.PasswordHash))
        {
            throw new UnauthorizedException(error);
        }

        // Only after the password: nobody else learns that the account exists.
        if (user.ClosedAt is not null) throw new UnauthorizedException("This account is closed. Ask the owner of the server.");

        user.LastLoginAt = DateTime.UtcNow;

        // One sign-in per student in an exam: the other devices are signed out when their access token ends.
        var exams = user.GroupId is { } groupId ? await _sessions.GetOpenExamsAsync(groupId) : [];
        var toTell = await LogOtherDeviceAsync(user, exams, refreshToken);
        if (exams.Count > 0) await _refreshTokenRepository.RevokeAllForUserAsync(user.Id);

        var result = await IssueTokensAsync(user);
        foreach (var exam in toTell) await _notifier.ChangedAsync(exam);
        return result;
    }

    // Writes in the log of each exam that another device was in use there. Returns those exams; the caller saves.
    private async Task<List<Session>> LogOtherDeviceAsync(User user, List<Session> exams, string? refreshToken)
    {
        if (exams.Count == 0 || await IsSignedInHereAsync(user, refreshToken)) return [];

        var found = new List<Session>();
        foreach (var exam in exams)
        {
            // A page that was open when the exam started may have got its token up to one lifetime before.
            // An older one was left signed in somewhere, for example at home, and nobody uses it.
            if (!await _refreshTokenRepository.IsSignedInAsync(user.Id, exam.OpenedAt!.Value - _tokenService.AccessTokenLifetime)) continue;
            _sessions.AddEvent(new SessionEvent { SessionId = exam.Id, StudentId = user.Id, Type = SessionEventType.OtherDevice });
            found.Add(exam);
        }

        return found;
    }

    // The same browser can ask for the password again, for example after it lost the connection for a moment.
    private async Task<bool> IsSignedInHereAsync(User user, string? refreshToken) =>
        !string.IsNullOrEmpty(refreshToken)
        && await _refreshTokenRepository.GetByHashAsync(_tokenService.HashToken(refreshToken)) is { RevokedAt: null } stored
        && stored.UserId == user.Id && stored.ExpiresAt > DateTime.UtcNow;

    public async Task<AuthResult> RefreshAsync(string refreshToken)
    {
        var hash = _tokenService.HashToken(refreshToken);
        var stored = await _refreshTokenRepository.GetByHashAsync(hash);

        if (stored is null)
        {
            throw new UnauthorizedException("Invalid refresh token.");
        }

        var now = DateTime.UtcNow;
        var otherTab = stored.ReplacedAt > now.AddSeconds(-_signIn.SharedCookieSeconds);
        if (stored.RevokedAt is not null && !otherTab)
        {
            // Exchanged long ago and shown again: somebody copied it. A device that was signed out is only refused,
            // or it would take with it the one that signed in after it.
            if (stored.ReplacedAt is not null) await _refreshTokenRepository.RevokeAllForUserAsync(stored.UserId);
            throw new UnauthorizedException("Invalid refresh token.");
        }

        if (stored.ExpiresAt <= now || stored.User?.ClosedAt is not null)
        {
            throw new UnauthorizedException("Invalid refresh token.");
        }

        // The first exchange decides until when the other tabs may use the old token.
        stored.RevokedAt ??= now;
        stored.ReplacedAt ??= now;
        return await IssueTokensAsync(stored.User!);
    }

    public async Task LogoutAsync(string refreshToken)
    {
        var hash = _tokenService.HashToken(refreshToken);
        var stored = await _refreshTokenRepository.GetByHashAsync(hash);

        if (stored is not null && stored.RevokedAt is null)
        {
            stored.RevokedAt = DateTime.UtcNow;
            await _refreshTokenRepository.SaveChangesAsync();
        }
    }

    public Task DeleteExpiredTokensAsync() => _refreshTokenRepository.DeleteExpiredAsync(DateTime.UtcNow);

    private async Task<AuthResult> IssueTokensAsync(User user)
    {
        var access  = _tokenService.CreateAccessToken(user);
        var refresh = _tokenService.GenerateRefreshToken();

        _refreshTokenRepository.Add(new RefreshToken
        {
            UserId    = user.Id,
            TokenHash = refresh.TokenHash,
            ExpiresAt = refresh.ExpiresAt
        });
        await _refreshTokenRepository.SaveChangesAsync();

        return new AuthResult
        {
            Response = access,
            RefreshToken = refresh.Token,
            RefreshTokenExpiresAt = refresh.ExpiresAt
        };
    }
}