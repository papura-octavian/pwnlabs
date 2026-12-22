namespace Pwnlabs.Api.RateLimiting;

/// <summary>How many attempts are allowed in one minute.</summary>
public class RateLimitOptions
{
    // For one account from one address: a class behind the same address does not block itself.
    public int LoginsPerMinute { get; set; } = 10;

    // For one address.
    public int RegistrationsPerMinute { get; set; } = 10;

    // For one user, over all their labs.
    public int FlagsPerMinute { get; set; } = 20;
}
