using System.ComponentModel.DataAnnotations;

namespace Pwnlabs.Application.Auth.Dtos;
public record RegisterRequest
{
    [Required]
    [StringLength(16, MinimumLength = 3)]
    [RegularExpression("^[a-zA-Z0-9_-]+$")]
    public string Username { get; init; }  = string.Empty;

    [Required]
    [StringLength(254)]
    [EmailAddress]
    public string Email { get; init; }  = string.Empty;

    [Required]
    [StringLength(128, MinimumLength = 8)]
    public string Password { get; init; }  = string.Empty;

    // The last part of an invitation link. Needed when the server is not open for everybody.
    [StringLength(40)]
    public string? Invitation { get; init; }
}