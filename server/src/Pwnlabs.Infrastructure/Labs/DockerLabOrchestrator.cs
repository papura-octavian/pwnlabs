using System.Diagnostics;
using Docker.DotNet;
using Docker.DotNet.Models;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Labs;

namespace Pwnlabs.Infrastructure.Labs;

public class DockerLabOrchestrator : ILabOrchestrator, IDisposable
{
    private const int GatewayPort = 8080;
    private const string RoomAlias = "room";

    // Ends in .internal because Ollama refuses requests for host names it does not consider local.
    private const string ModelAlias = "model.internal";

    private readonly DockerClient _docker;
    private readonly LabOptions _options;

    public DockerLabOrchestrator(IOptions<LabOptions> options)
    {
        _options = options.Value;
        _docker = new DockerClientConfiguration().CreateClient();
    }

    public async Task<StartedLab> StartLabAsync(LabSpec spec)
    {
        try
        {
            return await CreateAndStartAsync(spec);
        }
        catch
        {
            // A step failed half way (missing image, no free port...): do not leave the
            // networks and containers that were already created behind.
            await RemoveLabAsync(spec.LabId);
            throw;
        }
    }

    private async Task<StartedLab> CreateAndStartAsync(LabSpec spec)
    {
        // The room's network is "internal" for Docker: no way out to the internet or to the host.
        var networkName = NetworkName(spec.LabId);
        await CreateNetworkAsync(networkName, spec.LabId, isInternal: true);

        // Each companion has a closed network of its own, shared only with the main container:
        // in a duel, the code of one player must not reach the website of the other.
        foreach (var companion in spec.Companions)
        {
            await CreateNetworkAsync(InnerNetworkName(spec.LabId, companion.Name), spec.LabId, isInternal: true);
            await StartCompanionAsync(spec, companion);
        }

        // One variable per room flag: key "history" -> PWNLABS_FLAG_HISTORY.
        var env = spec.Flags
            .Select(f => $"PWNLABS_FLAG_{f.Key.ToUpperInvariant()}={f.Value}")
            .ToList();

        env.AddRange(spec.Settings?.Select(s => $"{s.Key}={s.Value}") ?? []);

        // The second player of a duel comes in through the next port of the room.
        var routes = Enumerable.Range(0, spec.Players)
            .Select(i => $"{GatewayPort + i}:{RoomAlias}:{spec.ContainerPort + i}").ToList();

        if (spec.Ai is not null)
        {
            // The room reaches the model through the gateway, and nothing else on the host.
            var model = new Uri(spec.Ai.BaseUrl);
            routes.Add($"{model.Port}:{model.Host}:{model.Port}");
            env.Add($"PWNLABS_AI_URL=http://{ModelAlias}:{model.Port}");
            env.Add($"PWNLABS_AI_MODEL={spec.Ai.Model}");
        }

        // 1. "docker create"
        var created = await _docker.Containers.CreateContainerAsync(new CreateContainerParameters
        {
            Image = spec.Image,
            Name = $"pwnlabs-{spec.LabId}",
            Env = env,
            Labels = LabLabels(spec),
            HostConfig = HardenedHostConfig(networkName),
            NetworkingConfig = Alias(networkName, RoomAlias)
        });

        foreach (var companion in spec.Companions)
        {
            await _docker.Networks.ConnectNetworkAsync(InnerNetworkName(spec.LabId, companion.Name),
                new NetworkConnectParameters { Container = created.ID });
        }

        // 2. "docker start"
        await _docker.Containers.StartContainerAsync(created.ID, new ContainerStartParameters());

        var ports = await StartGatewayAsync(spec, routes);
        return new StartedLab
        {
            ContainerId = created.ID,
            ContainerPort = ports[0],
            RivalPort = ports.ElementAtOrDefault(1)
        };
    }

    // The gateway is on the closed network and on one of its own, where Docker can publish a port.
    private async Task<List<int>> StartGatewayAsync(LabSpec spec, List<string> routes)
    {
        var edgeNetwork = EdgeNetworkName(spec.LabId);
        await CreateNetworkAsync(edgeNetwork, spec.LabId, isInternal: false);

        var portKeys = Enumerable.Range(0, spec.Players).Select(i => $"{GatewayPort + i}/tcp").ToList();
        var hostConfig = HardenedHostConfig(edgeNetwork);
        // This machine only, any free port: students come in through ILabGateway.
        hostConfig.PortBindings = portKeys.ToDictionary(key => key,
            _ => (IList<PortBinding>)[new PortBinding { HostIP = "127.0.0.1", HostPort = "" }]);
        // Docker Desktop knows this name already; on Linux it has to be mapped to the host.
        hostConfig.ExtraHosts = ["host.docker.internal:host-gateway"];

        var created = await _docker.Containers.CreateContainerAsync(new CreateContainerParameters
        {
            Image = _options.GatewayImage,
            Name = $"pwnlabs-{spec.LabId}-gateway",
            Cmd = routes,
            Labels = LabLabels(spec),
            ExposedPorts = portKeys.ToDictionary(key => key, _ => default(EmptyStruct)),
            HostConfig = hostConfig
        });

        await _docker.Networks.ConnectNetworkAsync(NetworkName(spec.LabId), new NetworkConnectParameters
        {
            Container = created.ID,
            EndpointConfig = new EndpointSettings { Aliases = [ModelAlias] }
        });

        await _docker.Containers.StartContainerAsync(created.ID, new ContainerStartParameters());

        var inspect = await _docker.Containers.InspectContainerAsync(created.ID);
        return portKeys.Select(key => int.Parse(inspect.NetworkSettings.Ports[key][0].HostPort)).ToList();
    }

    // A companion may run the player's own code, so it gets no flags and no published port.
    private async Task StartCompanionAsync(LabSpec spec, LabCompanion companion)
    {
        var networkName = InnerNetworkName(spec.LabId, companion.Name);

        var created = await _docker.Containers.CreateContainerAsync(new CreateContainerParameters
        {
            Image = companion.Image,
            Name = $"pwnlabs-{spec.LabId}-{companion.Name}",
            Labels = LabLabels(spec),
            HostConfig = HardenedHostConfig(networkName),
            // The alias is the host name the main container uses, e.g. http://target:8000.
            NetworkingConfig = Alias(networkName, companion.Name)
        });

        await _docker.Containers.StartContainerAsync(created.ID, new ContainerStartParameters());
    }

    private static NetworkingConfig Alias(string networkName, string alias) => new()
    {
        EndpointsConfig = new Dictionary<string, EndpointSettings>
        {
            [networkName] = new EndpointSettings { Aliases = [alias] }
        }
    };

    // The same restrictions for every container of a lab.
    private HostConfig HardenedHostConfig(string networkName)
    {
        var memoryBytes = _options.MemoryLimitMb * 1024L * 1024L;

        return new HostConfig
        {
            Memory = memoryBytes,
            MemorySwap = memoryBytes,
            CapDrop = ["ALL"],
            SecurityOpt = ["no-new-privileges"],
            PidsLimit = _options.PidsLimit,
            NanoCPUs = (long)(_options.CpuLimit * 1000000000),
            ReadonlyRootfs = true,
            Tmpfs = new Dictionary<string, string> { { "/tmp", "size=16m" } },
            NetworkMode = networkName,
        };
    }

    private async Task CreateNetworkAsync(string name, Guid labId, bool isInternal)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await _docker.Networks.CreateNetworkAsync(new NetworksCreateParameters
                {
                    Name = name,
                    Driver = "bridge",
                    Internal = isInternal,
                    IPAM = _options.NetworkPool == "" ? null : new IPAM
                    {
                        Config = [new IPAMConfig { Subnet = LabSubnet.Random(_options.NetworkPool) }]
                    },
                    Labels = new Dictionary<string, string>
                    {
                        ["pwnlabs.managed"] = "true",
                        ["pwnlabs.lab-id"] = labId.ToString(),
                    },
                });
                return;
            }
            catch (DockerApiException ex) when (attempt < 30 && ex.Message.Contains("overlap", StringComparison.OrdinalIgnoreCase))
            {
                // Another lab has this piece already: try a different one.
            }
        }
    }

    private static Dictionary<string, string> LabLabels(LabSpec spec) => new()
    {
        ["pwnlabs.managed"] = "true",
        ["pwnlabs.lab-id"] = spec.LabId.ToString(),
        ["pwnlabs.user-id"] = spec.UserId.ToString()
    };

    public async Task StopLabAsync(string containerId)
    {
        try
        {
            var response = await _docker.Containers.InspectContainerAsync(containerId);
            var labId = ParseLabId(response.Config.Labels);

            if (labId is null)
            {
                await RemoveContainerAsync(containerId);
                return;
            }

            await RemoveLabAsync(labId.Value);
        }
        catch (DockerContainerNotFoundException)
        {
            // Already removed (e.g. manually) - the desired state is reached.
        }
    }

    // Removes every container and network that carries the lab's label.
    private async Task RemoveLabAsync(Guid labId)
    {
        var filters = new Dictionary<string, IDictionary<string, bool>>
        {
            ["label"] = new Dictionary<string, bool> { [$"pwnlabs.lab-id={labId}"] = true }
        };

        var containers = await _docker.Containers.ListContainersAsync(
            new ContainersListParameters { All = true, Filters = filters });

        foreach (var container in containers)
        {
            await RemoveContainerAsync(container.ID);
        }

        var networks = await _docker.Networks.ListNetworksAsync(new NetworksListParameters { Filters = filters });

        foreach (var network in networks)
        {
            try
            {
                await _docker.Networks.DeleteNetworkAsync(network.ID);
            }
            catch (DockerNetworkNotFoundException)
            {
                // Already removed - the desired state is reached.
            }
        }
    }

    private async Task RemoveContainerAsync(string containerId)
    {
        try
        {
            // "docker stop" + "docker rm" in one call
            await _docker.Containers.RemoveContainerAsync(containerId, new ContainerRemoveParameters { Force = true });
        }
        catch (DockerContainerNotFoundException)
        {
            // Already removed - the desired state is reached.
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

    public async Task<string> GetLogsAsync(string containerId)
    {
        using var stream = await _docker.Containers.GetContainerLogsAsync(containerId,
            new ContainerLogsParameters { ShowStdout = true, ShowStderr = true, Tail = "200" }, CancellationToken.None);
        var (output, error) = await stream.ReadOutputToEndAsync(CancellationToken.None);
        return (output + error).Trim();
    }

    public async Task<string> RunSolverAsync(Guid labId, string solverImage, int roomPort, TimeSpan timeout, CancellationToken ct)
    {
        var created = await _docker.Containers.CreateContainerAsync(new CreateContainerParameters
        {
            Image = solverImage,
            Name = $"pwnlabs-{labId}-solver",
            Cmd = ["python", "/solve/solve.py", $"http://{RoomAlias}:{roomPort}"],
            Labels = LabLabels(new LabSpec(labId, Guid.Empty, solverImage, roomPort, new Dictionary<string, string>(), [])),
            HostConfig = HardenedHostConfig(NetworkName(labId))
        }, ct);

        await _docker.Containers.StartContainerAsync(created.ID, new ContainerStartParameters(), ct);

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(timeout);
        try
        {
            await _docker.Containers.WaitContainerAsync(created.ID, limit.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return await GetLogsAsync(created.ID) + $"\nsolve.py was stopped after {timeout.TotalSeconds} seconds.";
        }

        return await GetLogsAsync(created.ID);
    }

    public async Task<bool> ImageExistsAsync(string image)
    {
        try
        {
            await _docker.Images.InspectImageAsync(image);
            return true;
        }
        catch (DockerImageNotFoundException)
        {
            return false;
        }
    }

    public async Task<long> GetTotalMemoryMbAsync() => (await _docker.System.GetSystemInfoAsync()).MemTotal / (1024 * 1024);

    private static Guid? ParseLabId(IDictionary<string, string> labels)
    {
        if (labels.TryGetValue("pwnlabs.lab-id", out var text) && Guid.TryParse(text, out var labId))
        {
            return labId;
        }

        return null;
    }

    private static string NetworkName(Guid labId) => $"pwnlabs-lab-{labId}";

    private static string InnerNetworkName(Guid labId, string companion) => $"pwnlabs-lab-{labId}-{companion}";

    private static string EdgeNetworkName(Guid labId) => $"pwnlabs-lab-{labId}-edge";
}
