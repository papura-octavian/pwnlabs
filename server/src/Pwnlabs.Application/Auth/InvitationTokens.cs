using System.Security.Cryptography;

namespace Pwnlabs.Application.Auth;

public static class InvitationTokens
{
    // No letters that look like each other, because somebody may type it from another screen.
    private const string Letters = "abcdefghjkmnpqrstuvwxyz23456789";

    /// <summary>For example h7kq-29xw-m4tz-c8rn: about 79 bits, too many to guess in the days it works.</summary>
    public static string New() => string.Join('-', Enumerable.Range(0, 4).Select(_ => RandomNumberGenerator.GetString(Letters, 4)));
}
