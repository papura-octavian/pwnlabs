using Pwnlabs.Application.Auth.Dtos;

namespace Pwnlabs.Application.Auth;

public interface IAuthService
{
    Task<UserResponse> RegisterAsync(RegisterRequest request);
    Task<AuthResult> LoginAsync(LoginRequest request);
    Task<AuthResult> StudentLoginAsync(StudentLoginRequest request);
    Task<AuthResult> ChangePasswordAsync(Guid userId, ChangePasswordRequest request);
    Task<AuthOptionsResponse> GetOptionsAsync();
    Task<InvitationResponse> GetInvitationAsync(string token);
    Task<AuthResult> RefreshAsync(string refreshToken);
    Task LogoutAsync(string refreshToken);
    Task DeleteExpiredTokensAsync();
}