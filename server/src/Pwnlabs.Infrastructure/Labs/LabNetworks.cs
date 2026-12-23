using Docker.DotNet;
using Docker.DotNet.Models;

namespace Pwnlabs.Infrastructure.Labs;

internal static class LabNetworks
{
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
