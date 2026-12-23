namespace Pwnlabs.Domain.Entities;

/// <summary>The colours a user picked for the platform. The other shades are worked out from these by the client.</summary>
public class UserTheme
{
    public required string Background { get; set; }
    public required string Accent { get; set; }
    public required string Text { get; set; }

    // How strong the neon light around the accent is, from 0 to 100.
    public int Glow { get; set; }
}
