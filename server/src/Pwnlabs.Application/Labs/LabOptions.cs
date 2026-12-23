namespace Pwnlabs.Application.Labs;

public class LabOptions
{
    public int MemoryLimitMb  { get; set; }
    public long PidsLimit { get; set; }
    public double CpuLimit { get; set; }
    public int LifetimeMinutes  { get; set; }

    // How long a lab still runs after its last flag was found.
    public int MinutesAfterCompletion { get; set; } = 5;

    public int MaxActiveLabsPerUser  { get; set; }
    public int MaxActiveLabsServer { get; set; }

    // Address the platform listens on for the labs. 127.0.0.1 keeps them reachable from this
    // machine only; its address in the local network lets other devices reach their own labs.
    public string BindAddress { get; set; } = "127.0.0.1";

    // Host name or address shown to the user in the lab's URL.
    public string PublicHost { get; set; } = "127.0.0.1";

    // Ports a lab may get, as "first-last" (e.g. "20000-20999"), so one firewall
    // rule covers every lab. Empty means any free port.
    public string HostPortRange { get; set; } = "";

    // Connections open at the same time in one lab. More wait their turn.
    public int MaxConnectionsPerLab { get; set; } = 60;

    // Image of the container that stands between a lab's closed network and this machine.
    public string GatewayImage { get; set; } = "pwnlabs/lab-gateway:latest";

    // Ollama server and model used by the rooms with an AI in them ("usesAi" in room.json).
    // The address is the one seen from inside a container: host.docker.internal is the host.
    // Empty AiBaseUrl means the installation has no AI, so those rooms cannot be started.
    public string AiBaseUrl { get; set; } = "";
    public string AiModel { get; set; } = "";
}
