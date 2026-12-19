using System.Diagnostics;
using Docker.DotNet;
using Docker.DotNet.Models;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Labs;

namespace Pwnlabs.Infrastructure.Labs;

public class DockerLabOrchestrator : ILabOrchestrator, IDisposable
{
    private readonly DockerClient _docker;
    private readonly LabOptions _options;

    public DockerLabOrchestrator(IOptions<LabOptions> options)
    {
        _options = options.Value;
        _docker = new DockerClientConfiguration().CreateClient();
    }

    public async Task<StartedLab> StartLabAsync(string image, int containerPort, Guid labId, Guid userId,
        IReadOnlyDictionary<string, string> flags)
    {
        var portKey = $"{containerPort}/tcp";
        var memoryBytes = _options.MemoryLimitMb * 1024L * 1024L;
        var networkName = NetworkName(labId);

        await _docker.Networks.CreateNetworkAsync(new NetworksCreateParameters
        {
            Name = networkName,
            Driver = "bridge",
            Labels = new Dictionary<string, string> {
                ["pwnlabs.managed"] = "true",
                ["pwnlabs.lab-id"] = labId.ToString(),
            }, 
        });

        // 1. "docker create"
        var created = await _docker.Containers.CreateContainerAsync(new CreateContainerParameters
        {
            Image = image,
            Name = $"pwnlabs-{labId}",
            // One variable per room flag: key "history" -> PWNLABS_FLAG_HISTORY.
            Env = flags
                .Select(f => $"PWNLABS_FLAG_{f.Key.ToUpperInvariant()}={f.Value}")
                .ToList(),
            Labels = new Dictionary<string, string>
            {
                ["pwnlabs.managed"] = "true",
                ["pwnlabs.lab-id"] = labId.ToString(),
                ["pwnlabs.user-id"] = userId.ToString()
            },
            ExposedPorts = new Dictionary<string, EmptyStruct>
            {
                [portKey] = default
            },
            HostConfig = new HostConfig
            {
                PortBindings = new Dictionary<string, IList<PortBinding>>
                {
                    // Both come from config (Labs:BindAddress, Labs:HostPortRange).
                    // An empty HostPort lets Docker pick any free port; "20000-20999" makes it pick one in that range.
                    [portKey] = [new PortBinding { HostIP = _options.BindAddress, HostPort = _options.HostPortRange }]
                },
                Memory = memoryBytes,
                CapDrop = ["ALL"],
                SecurityOpt = ["no-new-privileges"],
                MemorySwap = memoryBytes,
                PidsLimit = _options.PidsLimit,
                NanoCPUs = (long)(_options.CpuLimit * 1000000000),
                ReadonlyRootfs = true,
                Tmpfs = new Dictionary<string, string> {{"/tmp", "size=16m"}},
                NetworkMode = networkName,
            }
        });

        // 2. "docker start"
        await _docker.Containers.StartContainerAsync(created.ID, new ContainerStartParameters());

        // 3. "docker port" / "docker inspect"
        var inspect = await _docker.Containers.InspectContainerAsync(created.ID);
        var hostPort = int.Parse(inspect.NetworkSettings.Ports[portKey][0].HostPort);

        return new StartedLab
        {
            ContainerId = created.ID,
            HostPort = hostPort
        };
    }

    public async Task StopLabAsync(string containerId)
    {
        try
        {
            var response = await _docker.Containers.InspectContainerAsync(containerId);
            var labId = ParseLabId(response.Config.Labels);

            // "docker stop" + "docker rm" intr-un singur apel
            await _docker.Containers.RemoveContainerAsync(containerId, new ContainerRemoveParameters
            {
                Force = true
            });

            if(labId is not null)
            {
                await _docker.Networks.DeleteNetworkAsync(NetworkName(labId.Value));
            }
        }
        catch (DockerContainerNotFoundException)
        {
            // Already removed (e.g. manually) - the desired state is reached.
        }
        catch (DockerNetworkNotFoundException)
        {
            // Already removed (e.g. manually) - the desired state is reached.
        }
    }

    public void Dispose()
    {
        _docker.Dispose();
    }

    public async Task<List<ManagedContainer>> ListManagedContainersAsync()
    {
        var containers = await _docker.Containers.ListContainersAsync(new ContainersListParameters
        {
            All = true,
            Filters = new Dictionary<string, IDictionary<string, bool>>
            {
                ["label"] = new Dictionary<string, bool> { ["pwnlabs.managed=true"] = true }
            }
        });

        return containers.Select(c => new ManagedContainer
        {
            ContainerId = c.ID,
            LabId = ParseLabId(c.Labels)
        }).ToList();
    }

    public async Task RemoveOrphanNetworksAsync()
    {
        var networks = await _docker.Networks.ListNetworksAsync(new NetworksListParameters
        {
            Filters = new Dictionary<string, IDictionary<string, bool>>
            {
                ["label"] = new Dictionary<string, bool> { ["pwnlabs.managed=true"] = true }
            }
        });

        foreach (var network in networks)
        {
            var inspected = await _docker.Networks.InspectNetworkAsync(network.ID);

            if (inspected.Containers is not null && inspected.Containers.Count > 0)
            {
                continue;
            }

            await _docker.Networks.DeleteNetworkAsync(inspected.ID);
        }
    }

    private static Guid? ParseLabId(IDictionary<string, string> labels)
    {
        if (labels.TryGetValue("pwnlabs.lab-id", out var text) && Guid.TryParse(text, out var labId))
        {
            return labId;
        }

        return null;
    }

    private static string NetworkName(Guid labId) => $"pwnlabs-lab-{labId}";
}
