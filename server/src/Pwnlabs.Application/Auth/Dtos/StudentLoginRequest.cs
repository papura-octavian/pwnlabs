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
/// <param name="CanRegister">Anybody may create a teacher account, without an invitation.</param>
/// <param name="HasOwner">False on a new installation, until somebody opens the link it shows.</param>
public record AuthOptionsResponse(bool CanRegister, bool HasOwner);

/// <param name="Name">Whom it is for; null for the owner of a new installation.</param>
/// <param name="From">The owner who sent it.</param>
public record InvitationResponse(bool IsOwner, string? Name, string? From);
