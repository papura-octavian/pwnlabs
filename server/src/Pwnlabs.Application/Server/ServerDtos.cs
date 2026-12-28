using System.ComponentModel.DataAnnotations;

namespace Pwnlabs.Application.Server;

/// <param name="TotalMemoryMb">What Docker can give to the labs.</param>
/// <param name="ComputerMemoryMb">What the computer has. On Windows and macOS, Docker gets only a part of it.</param>
/// <param name="FreeDiskMb">Null when it cannot be found out.</param>
/// <param name="MinFreeDiskMb">Below this, no room is installed.</param>
/// <param name="StudentMb">What one student needs in the heaviest room.</param>
/// <param name="LabsEach">Labs one student may keep open at the same time.</param>
/// <param name="HeaviestRooms">Those that count in the worst case, the heaviest first: as many as LabsEach can ever be.</param>
/// <param name="MostLabs">The most labs pwnlabs chooses by itself.</param>
/// <param name="MostDesktops">The same for the Kali desktops; 0 when this installation has none.</param>
/// <param name="Ai">Null when there is no Ollama, or it does not answer.</param>
/// <param name="AiComputer">The other computer that runs the AI models; null while this one does.</param>
public record ServerDetails(bool IsOwner, string? OwnerName, long TotalMemoryMb, long ComputerMemoryMb, int Processors, GraphicsCard? Card,
    long? FreeDiskMb, int MinFreeDiskMb, long MemoryMb, int StudentMb, int DesktopMb, int LabsEach, List<HeaviestRoom> HeaviestRooms, int MostLabs, int MostDesktops,
    int? LabLimit, int? DesktopLimit, ServerUse Use, ServerAi? Ai, AiComputer? AiComputer);

public record AiComputer(string Address, string Host);

public record AiComputerRequest
{
    [Required, StringLength(300)]
    public string Address { get; init; } = "";

    [StringLength(500)]
    public string? Key { get; init; }
}

/// <param name="Program">Ollama, or OpenAi for LM Studio and others like it.</param>
public record AiComputerFound(string Program, List<string> Models);

/// <param name="Title">Null for a room that another teacher made.</param>
public record HeaviestRoom(string? Title, int MemoryMb);

/// <param name="Missing">Models that rooms use and that are not on the server.</param>
public record ServerAi(List<ServerModel> Models, List<string> Missing);

/// <param name="NeedsMb">Graphics memory, about.</param>
/// <param name="Rooms">How many rooms use it.</param>
public record ServerModel(string Name, long SizeMb, long NeedsMb, int Rooms);

public record ServerSettingsRequest
{
    [Range(1024, 16 * 1024 * 1024)]
    public int MemoryMb { get; init; }

    // Null lets pwnlabs choose.
    [Range(1, 10_000)]
    public int? LabLimit { get; init; }

    [Range(0, 10_000)]
    public int? DesktopLimit { get; init; }

    public const int MostLabsEach = 10;

    [Range(1, MostLabsEach)]
    public int? LabsEach { get; init; }
}
