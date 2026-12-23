using Docker.DotNet;
using Docker.DotNet.Models;

namespace Pwnlabs.Infrastructure.Labs;

internal static class LabNetworks
{
    /// <summary>
    /// For every container that stands in more than one network. Docker lets containers route by default;
    /// a student with root in Kali could then send packets through one into a classmate's network.
    /// </summary>
    public static readonly Dictionary<string, string> NoForwarding = new() { ["net.ipv4.ip_forward"] = "0" };

    /// <summary>Creates a bridge network on a free piece of the configured range.</summary>
    public static async Task CreateAsync(DockerClient docker, string pool, string name, bool isInternal, Dictionary<string, string> labels)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await docker.Networks.CreateNetworkAsync(new NetworksCreateParameters
                {
                    Name = name,
                    Driver = "bridge",
                    Internal = isInternal,
                    // The host itself has no address in a closed network, so nothing in it can reach the host.
                    // Needs Docker 28 or newer.
                    Options = isInternal
                        ? new Dictionary<string, string> { ["com.docker.network.bridge.gateway_mode_ipv4"] = "isolated" }
                        : null,
                    IPAM = pool == "" ? null : new IPAM { Config = [new IPAMConfig { Subnet = LabSubnet.Random(pool) }] },
                    Labels = labels
                });
                return;
            }
            catch (DockerApiException ex) when (attempt < 30 && ex.Message.Contains("overlap", StringComparison.OrdinalIgnoreCase))
            {
                // Another lab has this piece already: try a different one.
            }
        }
    }
}
