namespace Pwnlabs.Application.Abstractions;

/// <summary>Everything the orchestrator needs to start one lab.</summary>
/// <param name="Flags">One generated flag per room flag, by flag key. The main container gets
/// each one as the environment variable PWNLABS_FLAG_&lt;KEY&gt;.</param>
public record LabSpec(
    Guid LabId,
    Guid UserId,
    string Image,
    int ContainerPort,
    IReadOnlyDictionary<string, string> Flags
);
