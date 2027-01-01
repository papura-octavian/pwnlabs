using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Labs;

public class LabOptions
{
    public int MemoryLimitMb  { get; set; }

    // The most a companion can ask for in room.json ("memoryMb"), for example to run a browser.
    public int MaxCompanionMemoryMb { get; set; } = 512;

    public int CompanionMemoryMb(int? asked) =>
        asked is null ? MemoryLimitMb : Math.Clamp(asked.Value, MemoryLimitMb, Math.Max(MemoryLimitMb, MaxCompanionMemoryMb));

    /// <summary>The most memory one lab of this room may take. The gateway in front of it is left out: it stays at a few MB.</summary>
    public int MaxLabMemoryMb(Room room) => MemoryLimitMb + room.Companions.Sum(c => CompanionMemoryMb(c.MemoryMb));

    /// <summary>What one student in this room usually takes: measured, or the most it may take. Two students share a duel.</summary>
    public int UsualStudentMemoryMb(Room room) => (room.UsualMemoryMb ?? MaxLabMemoryMb(room)) / Math.Max(1, room.Players);

    public long PidsLimit { get; set; }
    public double CpuLimit { get; set; }
    public int LifetimeMinutes  { get; set; }

    // What one press of "Add time" gives a lab. 0 takes the button away, also for teachers.
    public int ExtendMinutes { get; set; } = 60;

    // How many times a student can add time to one lab: the first at any moment, the others only in its last
    // minutes, so nobody keeps a place on the server for hours ahead. A teacher can always add time.
    public int MaxExtensions { get; set; } = 2;
    public int ExtendWindowMinutes { get; set; } = 15;

    // How long a lab still runs after its last flag was found.
    public int MinutesAfterCompletion { get; set; } = 5;

    // Used until the owner sets another number on the Server page.
    public int MaxActiveLabsPerUser { get; set; } = 1;

    // The most labs at the same time that pwnlabs chooses by itself, however much memory there is: more were never
    // tested. With more labs for each student, it is the most students. The owner can set another number on the Server page.
    public int MaxActiveLabsServer { get; set; } = 100;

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

    // Addresses the labs' own Docker networks are cut from, 16 for each network. Docker's default
    // is enough for about 30 networks, which is 10 to 15 labs. Pick a range your network does not
    // use; empty leaves the choice to Docker.
    public string NetworkPool { get; set; } = "10.213.0.0/16";

    // Image of the container that stands between a lab's closed network and this machine.
    public string GatewayImage { get; set; } = "pwnlabs/lab-gateway:latest";

    // Ollama server used by the rooms with an AI in them ("usesAi" in room.json).
    // The address is the one seen from inside a container: host.docker.internal is the host.
    // Empty means the installation has no AI, so those rooms cannot be started.
    public string AiBaseUrl { get; set; } = "";

    // The port of this computer where labs ask pwnlabs for the answers of a teacher's API key or of another computer.
    // 0 for any free one.
    public int AiDoorPort { get; set; } = 11435;

    // The address it listens on. Empty finds the one only containers reach.
    public string AiDoorAddress { get; set; } = "";

    // The model of a room that names none ("aiModel" in room.json).
    public string AiModel { get; set; } = "";

    // Models a teacher can choose for a room even when they are not on the server yet: they are then downloaded.
    public List<AiModelOption> AiModels { get; set; } = [];

    public bool HasAi => !string.IsNullOrWhiteSpace(AiBaseUrl);
    public string AiModelOf(Room room) => string.IsNullOrWhiteSpace(room.AiModel) ? AiModel : room.AiModel;
}

public record AiModelOption
{
    public string Name { get; init; } = "";
    // What has to be downloaded.
    public int SizeMb { get; init; }
}
