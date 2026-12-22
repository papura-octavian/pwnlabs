using System.ComponentModel.DataAnnotations;

namespace Pwnlabs.Application.Auth.Dtos;

public record StudentLoginRequest
{
    [Required]
    [StringLength(10)]
    public string ClassCode { get; init; } = string.Empty;

    [Required]
    [StringLength(40)]
    public string Username { get; init; } = string.Empty;

    [Required]
    [StringLength(128)]
    public string Password { get; init; } = string.Empty;
}

public record ChangePasswordRequest
{
    [Required]
    [StringLength(128)]
    public string CurrentPassword { get; init; } = string.Empty;

    [Required]
    [StringLength(128, MinimumLength = 8)]
    public string NewPassword { get; init; } = string.Empty;
}

/// <summary>What the sign-in pages need to know before anyone is signed in.</summary>
public record AuthOptionsResponse(bool CanRegister);
