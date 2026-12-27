using System.Net;
using System.Net.Sockets;

namespace Pwnlabs.Infrastructure.Ai;

/// <summary>
/// A teacher types the address of an API, and this server then calls it. Without this check they could reach the
/// computers of the school that only the server can see.
/// </summary>
public static class InternetAddress
{
    private static readonly IPNetwork[] Closed = new[]
    {
        "0.0.0.0/8", "10.0.0.0/8", "100.64.0.0/10", "127.0.0.0/8", "169.254.0.0/16", "172.16.0.0/12", "192.0.0.0/24", "192.0.2.0/24",
        "192.88.99.0/24", "192.168.0.0/16", "198.18.0.0/15", "198.51.100.0/24", "203.0.113.0/24", "224.0.0.0/3",
        // Inside 2000::/3: addresses that carry an IPv4 one, and those of the documentation.
        "2001::/23", "2001:db8::/32", "2002::/16", "3fff::/20"
    }.Select(IPNetwork.Parse).ToArray();

    private static readonly IPNetwork Internet6 = IPNetwork.Parse("2000::/3");

    public static bool Is(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        return (address.AddressFamily == AddressFamily.InterNetwork || Internet6.Contains(address)) && !Closed.Any(network => network.Contains(address));
    }
}
