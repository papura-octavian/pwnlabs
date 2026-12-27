using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Domain.Entities;

/// <summary>What the owner chose on the Server page. One row at most; null means that pwnlabs chooses.</summary>
public class ServerSettings
{
    public const int OnlyId = 1;

    public int Id { get; set; } = OnlyId;
    public int? MemoryMb { get; set; }
    public int? LabLimit { get; set; }
    public int? DesktopLimit { get; set; }

    // How many labs one student may keep open at the same time.
    public int? LabsEach { get; set; }

    // Another computer that runs the AI models; null while this one does.
    public string? AiAddress { get; set; }
    public AiFormat AiFormat { get; set; }

    // Encrypted; null when that computer asks for none.
    public string? AiLockedKey { get; set; }
}
