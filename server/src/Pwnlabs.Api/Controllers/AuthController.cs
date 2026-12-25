using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pwnlabs.Api.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Pwnlabs.Api.Startup;
using Pwnlabs.Application.Auth;
using Pwnlabs.Application.Auth.Dtos;

namespace Pwnlabs.Api.Controllers;

[Route("api/v1/auth")]
public class AuthController : ApiController
{
    private readonly IAuthService _authService;
    private readonly LoginRateLimiter _loginLimiter;
    private const string RefreshCookieName = "refreshToken";

    public AuthController(IAuthService authService, LoginRateLimiter loginLimiter)
    {
        _authService = authService;
        _loginLimiter = loginLimiter;
    }

    [HttpPost("register")]
    [EnableRateLimiting(AttemptLimits.RegisterPolicy)]
    public async Task<ActionResult<UserResponse>> Register(RegisterRequest registerRequest)
    {
        var response = await _authService.RegisterAsync(registerRequest);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest loginRequest)
    {
        if (!MayTry(loginRequest.Email)) return TooManyAttempts();
        return SignedIn(await _authService.LoginAsync(loginRequest));
    }

    [HttpPost("student-login")]
    public async Task<ActionResult<AuthResponse>> StudentLogin(StudentLoginRequest request)
    {
        if (!MayTry($"{request.ClassCode.Trim()}/{request.Username}")) return TooManyAttempts();
        return SignedIn(await _authService.StudentLoginAsync(request, Request.Cookies[RefreshCookieName]));
    }

    // The only thing an account with a generated password may do.
    [HttpPost("change-password")]
    [Authorize(Policies.AnyPassword)]
    public async Task<ActionResult<AuthResponse>> ChangePassword(ChangePasswordRequest request)
    {
        if (!MayTry(CurrentUserId.ToString())) return TooManyAttempts();
        return SignedIn(await _authService.ChangePasswordAsync(CurrentUserId, request));
    }

    [HttpGet("options")]
    public Task<AuthOptionsResponse> GetOptions() => _authService.GetOptionsAsync();

    [HttpGet("invitations/{token}")]
    [EnableRateLimiting(AttemptLimits.RegisterPolicy)]
    public Task<InvitationResponse> GetInvitation(string token) => _authService.GetInvitationAsync(token);

    private bool MayTry(string account) =>
        _loginLimiter.TryAcquire(account, HttpContext.Connection.RemoteIpAddress?.ToString());

    private ObjectResult TooManyAttempts() => StatusCode(StatusCodes.Status429TooManyRequests, AttemptLimits.TooManyRequests);

    private OkObjectResult SignedIn(AuthResult result)
    {
        SetRefreshCookie(result.RefreshToken, result.RefreshTokenExpiresAt);
        return Ok(result.Response);
    }

    [HttpPost("refresh")]
    public async Task<ActionResult<AuthResponse>> Refresh()
    {
        var token = Request.Cookies[RefreshCookieName];
        if (string.IsNullOrEmpty(token))
        {
            return Unauthorized();
        }

        var result = await _authService.RefreshAsync(token);
        SetRefreshCookie(result.RefreshToken, result.RefreshTokenExpiresAt);
        return Ok(result.Response);
    }

    [HttpPost("logout")]
    public async Task<ActionResult> Logout()
    {
        var token = Request.Cookies[RefreshCookieName];
        if (!string.IsNullOrEmpty(token))
        {
            await _authService.LogoutAsync(token);
        }

        Response.Cookies.Delete(RefreshCookieName, new CookieOptions 
        { 
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/api/v1/auth",
        });
        return NoContent();
    }

    private void SetRefreshCookie(string token, DateTime expiresAt)
    {
        Response.Cookies.Append(RefreshCookieName, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/api/v1/auth",
            Expires = expiresAt
        });
    }
}