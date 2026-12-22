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

    // Host address Docker publishes each lab's port on. 127.0.0.1 keeps labs reachable
    // from this machine only; the host-only adapter address (e.g. 192.168.56.1) lets a VM reach them.
    public string BindAddress { get; set; } = "127.0.0.1";

    // Host name or address shown to the user in the lab's URL.
    public string PublicHost { get; set; } = "127.0.0.1";

    // Host ports Docker may pick from, as "first-last" (e.g. "20000-20999"), so one firewall
    // rule covers every lab. Empty means any free port.
    public string HostPortRange { get; set; } = "";

    // Ollama server and model used by the rooms with an AI in them ("usesAi" in room.json).
    // The address is the one seen from inside a container: host.docker.internal is the host.
    // Empty AiBaseUrl means the installation has no AI, so those rooms cannot be started.
    public string AiBaseUrl { get; set; } = "";
    public string AiModel { get; set; } = "";
}
