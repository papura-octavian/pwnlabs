using Docker.DotNet;
using Docker.DotNet.Models;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Application.Labs;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Infrastructure.Labs;

/// <summary>
/// A desktop lives on a closed network of its own. A gateway container brings its two screens to
/// this machine, and one small container for each lab brings the lab's web address in.
/// </summary>
public sealed class DockerDesktopOrchestrator(IOptions<LabOptions> labOptions, IOptions<DesktopOptions> options) : IDesktopOrchestrator, IDisposable
{
    private const string Label = "pwnlabs.desktop-id";
    private static readonly string[] Screens = ["5901/tcp", "5902/tcp"];
    private readonly DockerClient _docker = new DockerClientConfiguration().CreateClient();

    public async Task<StartedDesktop> StartAsync(Guid desktopId)
    {
        try
        {
            var limits = options.Value;
            var labels = new Dictionary<string, string> { [Label] = desktopId.ToString() };
            await LabNetworks.CreateAsync(_docker, labOptions.Value.NetworkPool, NetworkName(desktopId), isInternal: true, labels);
            await LabNetworks.CreateAsync(_docker, labOptions.Value.NetworkPool, NetworkName(desktopId) + "-edge", isInternal: false, labels);

            var desktop = await _docker.Containers.CreateContainerAsync(new CreateContainerParameters
            {
                Image = limits.Image,
                Name = $"pwnlabs-desktop-{desktopId}",
                Hostname = "kali",
                Labels = labels,
                NetworkingConfig = Alias(NetworkName(desktopId), "desktop"),
                HostConfig = new HostConfig
                {
                    NetworkMode = NetworkName(desktopId),
                    Memory = limits.MemoryMb * 1024L * 1024L,
                    MemorySwap = limits.MemoryMb * 1024L * 1024L,
                    NanoCPUs = (long)(limits.CpuLimit * 1_000_000_000),
                    PidsLimit = 1024,
                    ShmSize = 256 * 1024 * 1024,
                    // Root with sudo, but only with the rights that stay inside this container. Among those
                    // left out: SYS_ADMIN (mounts), NET_ADMIN (routes), SYS_PTRACE, SYS_MODULE, MKNOD.
                    CapDrop = ["ALL"],
                    CapAdd = ["CHOWN", "DAC_OVERRIDE", "FOWNER", "SETUID", "SETGID", "KILL", "NET_RAW", "NET_BIND_SERVICE", "AUDIT_WRITE"],
                    Sysctls = LabNetworks.NoForwarding,
                    // Nothing a student saves reaches the server's disk, and it is gone with the desktop.
                    ReadonlyRootfs = true,
                    Tmpfs = new Dictionary<string, string>
                    {
                        // exec: a student has to run the programs they download or build.
                        ["/tmp"] = "exec,size=256m,mode=1777",
                        ["/home/kali"] = $"exec,size={limits.HomeMb}m,uid=1000,gid=1000,mode=700",
                        ["/root"] = "exec,size=64m,mode=700",
                        ["/run"] = "size=16m,mode=755"
                    }
                }
            });
            await _docker.Containers.StartContainerAsync(desktop.ID, new ContainerStartParameters());

            var gateway = await _docker.Containers.CreateContainerAsync(new CreateContainerParameters
            {
                Image = labOptions.Value.GatewayImage,
                Name = $"pwnlabs-desktop-{desktopId}-gateway",
                Cmd = ["5901:desktop:5901", "5902:desktop:5902"],
                Labels = labels,
                ExposedPorts = Screens.ToDictionary(key => key, _ => default(EmptyStruct)),
                HostConfig = SmallHost(NetworkName(desktopId) + "-edge", Screens.ToDictionary(key => key,
                    _ => (IList<PortBinding>)[new PortBinding { HostIP = "127.0.0.1", HostPort = "" }]))
            });
            await _docker.Networks.ConnectNetworkAsync(NetworkName(desktopId), new NetworkConnectParameters { Container = gateway.ID });
            await _docker.Containers.StartContainerAsync(gateway.ID, new ContainerStartParameters());

            var ports = (await _docker.Containers.InspectContainerAsync(gateway.ID)).NetworkSettings.Ports;
            return new StartedDesktop(int.Parse(ports[Screens[0]][0].HostPort), int.Parse(ports[Screens[1]][0].HostPort));
        }
        catch
        {
            await StopAsync(desktopId);
            throw;
        }
    }

    public async Task StopAsync(Guid desktopId)
    {
        var filters = Labelled($"{Label}={desktopId}");
        await RemoveContainersAsync(filters);

        foreach (var network in await _docker.Networks.ListNetworksAsync(new NetworksListParameters { Filters = filters }))
        {
            // The links to labs belong to the labs, but a network goes only when it is empty.
            var inside = await _docker.Networks.InspectNetworkAsync(network.ID);
            foreach (var container in inside.Containers?.Keys.ToList() ?? []) await RemoveAsync(container);
            await _docker.Networks.DeleteNetworkAsync(network.ID);
        }
    }

    public async Task<List<Guid>> GetRunningAsync() =>
        (await _docker.Containers.ListContainersAsync(new ContainersListParameters { All = true, Filters = Labelled(Label) }))
        .Select(c => Guid.Parse(c.Labels[Label])).Distinct().ToList();

    public async Task LinkAsync(Guid desktopId, LabInstance lab, string hostName, int roomPort, IReadOnlyList<int> ports)
    {
        await UnlinkAsync(lab.Id);

        // In a duel both players share the containers of the first one's lab, each with a port of their own.
        var room = await _docker.Containers.InspectContainerAsync(lab.ContainerId);
        var containersLabId = room.Config.Labels["pwnlabs.lab-id"];
        var port = containersLabId == lab.Id.ToString() ? roomPort : roomPort + 1;

        var link = await _docker.Containers.CreateContainerAsync(new CreateContainerParameters
        {
            Image = labOptions.Value.GatewayImage,
            Name = LinkName(lab.Id),
            Cmd = ports.Count == 0 ? [$"80:room:{port}"] : ports.Select(p => $"{p}:room:{p}").ToList(),
            // Carries the labels of the lab, so it is removed together with it.
            Labels = new Dictionary<string, string> { ["pwnlabs.managed"] = "true", ["pwnlabs.lab-id"] = containersLabId },
            HostConfig = SmallHost(NetworkName(desktopId)),
            NetworkingConfig = Alias(NetworkName(desktopId), hostName)
        });
        await _docker.Networks.ConnectNetworkAsync($"pwnlabs-lab-{containersLabId}", new NetworkConnectParameters { Container = link.ID });
        await _docker.Containers.StartContainerAsync(link.ID, new ContainerStartParameters());

        // The student's Kali also joins the lab's own network, as "kali", so the room can open a connection
        // back to it: a reverse shell from a machine the student broke into. It joins only this student's
        // lab network, never another's, and Kali does not route between networks (ip_forward=0), so one
        // student's target can reach this Kali and nothing else.
        await JoinLabNetworkAsync(desktopId, containersLabId);
    }

    private async Task JoinLabNetworkAsync(Guid desktopId, string labId)
    {
        try
        {
            await _docker.Networks.ConnectNetworkAsync($"pwnlabs-lab-{labId}", new NetworkConnectParameters
            {
                Container = $"pwnlabs-desktop-{desktopId}",
                EndpointConfig = new EndpointSettings { Aliases = ["kali"] }
            });
        }
        catch (DockerApiException)
        {
            // Already on this network (a re-link): the desired state is reached.
        }
    }

    public Task UnlinkAsync(Guid labId) => RemoveAsync(LinkName(labId));

    public void Dispose() => _docker.Dispose();

    private static HostConfig SmallHost(string network, IDictionary<string, IList<PortBinding>>? ports = null) => new()
    {
        NetworkMode = network,
        PortBindings = ports,
        Memory = 32 * 1024 * 1024,
        MemorySwap = 32 * 1024 * 1024,
        PidsLimit = 100,
        CapDrop = ["ALL"],
        SecurityOpt = ["no-new-privileges"],
        Sysctls = LabNetworks.NoForwarding,
        ReadonlyRootfs = true
    };

    private async Task RemoveContainersAsync(IDictionary<string, IDictionary<string, bool>> filters)
    {
        foreach (var container in await _docker.Containers.ListContainersAsync(new ContainersListParameters { All = true, Filters = filters }))
        {
            await RemoveAsync(container.ID);
        }
    }

    private Task RemoveAsync(string container) => ContainerRemoval.RemoveAsync(_docker, container);

    private static Dictionary<string, IDictionary<string, bool>> Labelled(string label) =>
        new() { ["label"] = new Dictionary<string, bool> { [label] = true } };

    private static NetworkingConfig Alias(string network, string alias) => new()
    {
        EndpointsConfig = new Dictionary<string, EndpointSettings> { [network] = new EndpointSettings { Aliases = [alias] } }
    };

    private static string NetworkName(Guid desktopId) => $"pwnlabs-desktop-{desktopId}";
    private static string LinkName(Guid labId) => $"pwnlabs-{labId}-kali";
}
