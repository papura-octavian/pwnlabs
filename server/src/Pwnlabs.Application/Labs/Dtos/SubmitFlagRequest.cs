using System.ComponentModel.DataAnnotations;

namespace Pwnlabs.Application.Labs.Dtos;

public record SubmitFlagRequest
{
    [Required]
    [MaxLength(100)]
    public string Flag { get; init; } = string.Empty;
}
