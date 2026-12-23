using System.ComponentModel.DataAnnotations;

namespace Pwnlabs.Application.Themes;

public record ThemeDto
{
    private const string Colour = "#[0-9a-fA-F]{6}";

    [Required]
    [RegularExpression(Colour)]
    public string Background { get; init; } = string.Empty;

    [Required]
    [RegularExpression(Colour)]
    public string Accent { get; init; } = string.Empty;

    [Required]
    [RegularExpression(Colour)]
    public string Text { get; init; } = string.Empty;

    [Range(0, 100)]
    public int Glow { get; init; }
}
