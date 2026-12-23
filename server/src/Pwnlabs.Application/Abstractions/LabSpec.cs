namespace Pwnlabs.Application.Abstractions;

/// <summary>Everything the orchestrator needs to start one lab.</summary>
/// <param name="Flags">One generated flag per room flag, by flag key. The main container gets
/// each one as the environment variable PWNLABS_FLAG_&lt;KEY&gt;.</param>
/// <param name="Companions">Extra containers, reachable only from the main container.
/// They may run the player's own code, so they never get the flags.</param>
/// <param name="Ai">The language model of an AI room; null for every other room.</param>
/// <param name="Players">2 for a duel: the room then also listens on ContainerPort + 1.</param>
/// <param name="Settings">Extra environment variables for the main container.</param>
public record LabSpec(
    Guid LabId,
    Guid UserId,
    string Image,
    int ContainerPort,
    IReadOnlyDictionary<string, string> Flags,
    IReadOnlyList<LabCompanion> Companions,
    LabAi? Ai = null,
    int Players = 1,
    IReadOnlyDictionary<string, string>? Settings = null
);

public record LabCompanion(string Name, string Image);

public record LabAi(string BaseUrl, string Model);
