using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Abstractions;

/// <summary>Everything the orchestrator needs to start one lab.</summary>
/// <param name="Flags">One generated flag per room flag, by flag key. The main container gets
/// each one as the environment variable PWNLABS_FLAG_&lt;KEY&gt;.</param>
/// <param name="Companions">Extra containers, each reachable only from the machine in front of it.
/// They may run the player's own code, so they get a flag only when the room asks for it.</param>
/// <param name="Ai">The language model of an AI room; null for every other room.</param>
/// <param name="Players">2 for a duel: the room then also listens on ContainerPort + 1.</param>
/// <param name="Settings">Extra environment variables for the main container.</param>
/// <param name="NeedsRoot">Root, sudo and SUID work inside the main container.</param>
public record LabSpec(
    Guid LabId,
    Guid UserId,
    string Image,
    int ContainerPort,
    IReadOnlyDictionary<string, string> Flags,
    IReadOnlyList<LabCompanion> Companions,
    LabAi? Ai = null,
    int Players = 1,
    IReadOnlyDictionary<string, string>? Settings = null,
    bool NeedsRoot = false
);

/// <param name="Behind">The companion in front of this one; null when that is the main container.</param>
/// <param name="Flags">Keys of the flags this machine gets instead of the main container.</param>
/// <param name="MemoryMb">Null for the memory every container of a lab gets.</param>
public record LabCompanion(string Name, string Image, string? Behind = null, IReadOnlyList<string>? Flags = null, int? MemoryMb = null,
    bool NeedsRoot = false)
{
    public static List<LabCompanion> Of(Room room) =>
        room.Companions.Select(c => new LabCompanion(c.Name, c.Image, c.Behind, c.Flags.Count == 0 ? null : c.Flags, c.MemoryMb, c.NeedsRoot)).ToList();
}

public record LabAi(string BaseUrl, string Model);
