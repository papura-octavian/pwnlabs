using System.Diagnostics;
using System.Net;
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
    private volatile ReadMachine? _machine;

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

    public async Task<IPAddress?> GetBridgeAddressAsync()
    {
        try
        {
            var network = await _docker.Networks.InspectNetworkAsync("bridge");
            return IPAddress.TryParse(network.IPAM?.Config?.FirstOrDefault()?.Gateway, out var address) ? address : null;
        }
        catch (DockerNetworkNotFoundException)
        {
            return null;
        }
    }

    private async Task<StartedLab> CreateAndStartAsync(LabSpec spec)
    {
        // The room's network is "internal" for Docker: no way out to the internet or to the host.
        // Each companion has a closed network of its own, shared only with the machine in front of it:
        // in a duel, the code of one player must not reach the website of the other, and in a room with
        // several machines the only way to the last one goes through the others.
        // Task.WhenAll waits for every step even when one fails, so the cleanup after it misses nothing.
        await Task.WhenAll([
            CreateNetworkAsync(NetworkName(spec.LabId), spec.LabId, isInternal: true),
            CreateNetworkAsync(EdgeNetworkName(spec.LabId), spec.LabId, isInternal: false),
            .. spec.Companions.Select(c => CreateNetworkAsync(InnerNetworkName(spec.LabId, c.Name), spec.LabId, isInternal: true))
        ]);

        // One variable per room flag: key "history" -> PWNLABS_FLAG_HISTORY.
        var elsewhere = spec.Companions.SelectMany(c => c.Flags ?? []).ToHashSet();
        var env = FlagVariables(spec, spec.Flags.Keys.Where(key => !elsewhere.Contains(key)));

        env.AddRange(spec.Settings?.Select(s => $"{s.Key}={s.Value}") ?? []);

        // The second player of a duel comes in through the next port of the room.
        var routes = Enumerable.Range(0, spec.Players)
            .Select(i => $"{GatewayPort + i}:{RoomAlias}:{spec.ContainerPort + i}").ToList();

        if (spec.Ai is not null)
        {
            // The room reaches the model through the gateway, and nothing else on the host.
            var model = new Uri(spec.Ai.BaseUrl);
            routes.Add($"{model.Port}:{model.Host}:{model.Port}");
            env.Add($"PWNLABS_AI_URL=http://{ModelAlias}:{model.Port}{model.AbsolutePath.TrimEnd('/')}");
            env.Add($"PWNLABS_AI_MODEL={spec.Ai.Model}");
        }

        var room = StartRoomAsync(spec, env);
        var gateway = StartGatewayAsync(spec, routes);
        await Task.WhenAll(room, gateway);

        var ports = await gateway;
        return new StartedLab
        {
            ContainerId = await room,
            ContainerPort = ports[0],
            RivalPort = ports.ElementAtOrDefault(1)
        };
    }

    private async Task<string> StartRoomAsync(LabSpec spec, List<string> env)
    {
        // The companions first: the room may call them as soon as it runs.
        await Task.WhenAll(spec.Companions.Select(c => StartCompanionAsync(spec, c)));

        // 1. "docker create"
        var networkName = NetworkName(spec.LabId);
        var created = await _docker.Containers.CreateContainerAsync(new CreateContainerParameters
        {
            Image = spec.Image,
            Name = $"pwnlabs-{spec.LabId}",
            Env = env,
            Labels = LabLabels(spec),
            HostConfig = HardenedHostConfig(networkName, needsRoot: spec.NeedsRoot),
            NetworkingConfig = Alias(networkName, RoomAlias)
        });

        await ConnectToNextAsync(spec, created.ID, null, RoomAlias);

        // 2. "docker start"
        await _docker.Containers.StartContainerAsync(created.ID, new ContainerStartParameters());
        return created.ID;
    }

    // The gateway is on the closed network and on one of its own, where Docker can publish a port.
    private async Task<List<int>> StartGatewayAsync(LabSpec spec, List<string> routes)
    {
        var edgeNetwork = EdgeNetworkName(spec.LabId);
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

    private static List<string> FlagVariables(LabSpec spec, IEnumerable<string> keys) =>
        keys.Select(key => $"PWNLABS_FLAG_{key.ToUpperInvariant()}={spec.Flags[key]}").ToList();

    /// <summary>Puts a machine in the networks of the companions that stand behind it.</summary>
    private async Task ConnectToNextAsync(LabSpec spec, string containerId, string? name, string alias)
    {
        foreach (var next in spec.Companions.Where(c => c.Behind == name))
        {
            await _docker.Networks.ConnectNetworkAsync(InnerNetworkName(spec.LabId, next.Name), new NetworkConnectParameters
            {
                Container = containerId,
                EndpointConfig = new EndpointSettings { Aliases = [alias] }
            });
        }
    }

    // A companion may run the player's own code, so it has no published port and only the flags meant for it.
    private async Task StartCompanionAsync(LabSpec spec, LabCompanion companion)
    {
        var networkName = InnerNetworkName(spec.LabId, companion.Name);

        var created = await _docker.Containers.CreateContainerAsync(new CreateContainerParameters
        {
            Image = companion.Image,
            Name = $"pwnlabs-{spec.LabId}-{companion.Name}",
            // One image can hold all the machines of a room: this tells each one which it is.
            Env = [$"PWNLABS_COMPANION={companion.Name}", .. FlagVariables(spec, companion.Flags ?? [])],
            Labels = LabLabels(spec),
            HostConfig = HardenedHostConfig(networkName, companion.MemoryMb, companion.NeedsRoot),
            // The alias is the host name the main container uses, e.g. http://target:8000.
            NetworkingConfig = Alias(networkName, companion.Name)
        });

        await ConnectToNextAsync(spec, created.ID, companion.Name, companion.Name);
        await _docker.Containers.StartContainerAsync(created.ID, new ContainerStartParameters());
    }

    private static NetworkingConfig Alias(string networkName, string alias) => new()
    {
        EndpointsConfig = new Dictionary<string, EndpointSettings>
        {
            [networkName] = new EndpointSettings { Aliases = [alias] }
        }
    };

    // What root needs to log users in, change to them and read their files. Left out, as in the Kali desktop: mounts
    // (SYS_ADMIN), routes (NET_ADMIN), forged packets (NET_RAW), other processes' memory (SYS_PTRACE) and devices (MKNOD).
    private static readonly string[] RootRights = ["CHOWN", "DAC_OVERRIDE", "FOWNER", "SETUID", "SETGID", "KILL", "SYS_CHROOT"];

    // The same restrictions for every container of a lab. One that asks for root gets it only inside itself.
    private HostConfig HardenedHostConfig(string networkName, int? memoryMb = null, bool needsRoot = false)
    {
        var memoryBytes = _options.CompanionMemoryMb(memoryMb) * 1024L * 1024L;

        return new HostConfig
        {
            Memory = memoryBytes,
            MemorySwap = memoryBytes,
            // A room that a student brings down comes back with the same flags; one that never starts is not tried forever.
            RestartPolicy = new RestartPolicy { Name = RestartPolicyKind.OnFailure, MaximumRetryCount = 10 },
            CapDrop = ["ALL"],
            CapAdd = needsRoot ? RootRights : [],
            // Without this line sudo and SUID programs work.
            SecurityOpt = needsRoot ? [] : ["no-new-privileges"],
            Sysctls = LabNetworks.NoForwarding,
            PidsLimit = _options.PidsLimit,
            NanoCPUs = (long)(_options.CpuLimit * 1000000000),
            ReadonlyRootfs = true,
            Tmpfs = new Dictionary<string, string> { { "/tmp", "size=16m" } },
            NetworkMode = networkName,
        };
    }

    private Task CreateNetworkAsync(string name, Guid labId, bool isInternal) =>
        LabNetworks.CreateAsync(_docker, _options.NetworkPool, name, isInternal, new Dictionary<string, string>
        {
            ["pwnlabs.managed"] = "true",
            ["pwnlabs.lab-id"] = labId.ToString()
        });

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

    public async Task TellRoomAsync(string containerId, string line)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        // The line is an argument, not a part of the script.
        var exec = await _docker.Exec.CreateContainerExecAsync(containerId, new ContainerExecCreateParameters
        {
            Cmd = ["sh", "-c", "echo \"$0\" >> /tmp/pwnlabs-clock", line],
            AttachStderr = true
        }, limit.Token);

        using var stream = await _docker.Exec.StartContainerExecAsync(exec.ID, new ContainerExecStartParameters(), limit.Token);
        var (_, error) = await stream.ReadOutputToEndAsync(limit.Token);
        if ((await _docker.Exec.InspectContainerExecAsync(exec.ID, limit.Token)).ExitCode != 0)
        {
            throw new InvalidOperationException($"The room did not take the line: {error.Trim()}");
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

        await Task.WhenAll(containers.Select(c => RemoveContainerAsync(c.ID)));

        var networks = await _docker.Networks.ListNetworksAsync(new NetworksListParameters { Filters = filters });
        await Task.WhenAll(networks.Select(n => RemoveNetworkAsync(n.ID)));
    }

    private async Task RemoveNetworkAsync(string networkId)
    {
        try
        {
            // The student's Kali may be attached to this lab network for reverse shells. It is not a lab
            // container, so it was not removed above; disconnect it (and anything else left) so the network
            // can go. Force, because the endpoint's container keeps running.
            var network = await _docker.Networks.InspectNetworkAsync(networkId);
            foreach (var endpoint in network.Containers?.Keys.ToList() ?? [])
            {
                try
                {
                    await _docker.Networks.DisconnectNetworkAsync(networkId,
                        new NetworkDisconnectParameters { Container = endpoint, Force = true });
                }
                catch (DockerApiException)
                {
                    // Gone already, or never there.
                }
            }

            await _docker.Networks.DeleteNetworkAsync(networkId);
        }
        catch (DockerNetworkNotFoundException)
        {
            // Already removed - the desired state is reached.
        }
    }

    private Task RemoveContainerAsync(string containerId) => ContainerRemoval.RemoveAsync(_docker, containerId);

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

    // Asked at every start of a lab, and it changes only when somebody changes the settings of Docker.
    public async Task<LabMachine> GetMachineAsync()
    {
        if (_machine is { } known && DateTime.UtcNow - known.ReadAt < TimeSpan.FromMinutes(1)) return known.Machine;

        var info = await _docker.System.GetSystemInfoAsync();
        var machine = new LabMachine(info.MemTotal / (1024 * 1024), (int)info.NCPU, info.DockerRootDir ?? "");
        _machine = new ReadMachine(machine, DateTime.UtcNow);
        return machine;
    }

    private sealed record ReadMachine(LabMachine Machine, DateTime ReadAt);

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
