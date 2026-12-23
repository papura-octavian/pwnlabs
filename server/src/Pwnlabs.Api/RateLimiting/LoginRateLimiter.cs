using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;

namespace Pwnlabs.Api.RateLimiting;

/// <summary>
/// Limits sign-in attempts per account and address. It is not a middleware policy because the
/// account is in the request body, which is read only when the action runs.
/// </summary>
public sealed class LoginRateLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<string> _limiter;

    public LoginRateLimiter(IOptions<RateLimitOptions> options)
    {
        _limiter = PartitionedRateLimiter.Create<string, string>(key =>
            RateLimitPartition.GetFixedWindowLimiter(key, _ => AttemptLimits.PerMinute(options.Value.LoginsPerMinute)));
    }

    public bool TryAcquire(string account, string? address)
    {
        using var lease = _limiter.AttemptAcquire($"{address}|{account.Trim().ToUpperInvariant()}");
        return lease.IsAcquired;
    }

    public void Dispose() => _limiter.Dispose();
}
