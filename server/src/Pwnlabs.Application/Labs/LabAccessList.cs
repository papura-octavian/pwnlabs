using System.Collections.Concurrent;
using System.Net;
using Microsoft.Extensions.Options;

namespace Pwnlabs.Application.Labs;

/// <summary>
/// Which addresses each user works from. A lab accepts a connection only from an address its owner
/// uses pwnlabs from. An address is used instead of a cookie so that command line tools (curl,
/// sqlmap, nmap) work too. Limit: people behind one shared address are not told apart.
/// </summary>
public class LabAccessList(IOptions<LabOptions> options)
{
    private readonly ConcurrentDictionary<(Guid UserId, IPAddress Address), DateTime> _seen = new();

    // As long as a lab can live with the time a student adds, so a lab does not lock its owner out while they work in it.
    private readonly TimeSpan _validFor = TimeSpan.FromMinutes(
        options.Value.LifetimeMinutes + options.Value.MaxExtensions * options.Value.ExtendMinutes);

    public void Remember(Guid userId, IPAddress address)
    {
        var now = DateTime.UtcNow;
        _seen[(userId, Normalize(address))] = now;

        foreach (var entry in _seen)
        {
            if (now - entry.Value > _validFor) _seen.TryRemove(entry);
        }
    }

    public bool IsAllowed(Guid userId, IPAddress address) =>
        _seen.TryGetValue((userId, Normalize(address)), out var seen) && DateTime.UtcNow - seen <= _validFor;

    // Every address of the form 127.x.x.x or ::1 is this machine.
    private static IPAddress Normalize(IPAddress address)
    {
        if (IPAddress.IsLoopback(address)) return IPAddress.Loopback;
        return address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
    }
}
