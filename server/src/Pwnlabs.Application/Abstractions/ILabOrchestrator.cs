namespace Pwnlabs.Application.Abstractions;

public interface ILabOrchestrator
{
    /// <param name="flags">One generated flag per room flag, by flag key. The container gets
    /// each one as the environment variable PWNLABS_FLAG_&lt;KEY&gt;.</param>
    Task<StartedLab> StartLabAsync(string image, int containerPort, Guid labId, Guid userId,
        IReadOnlyDictionary<string, string> flags);
    Task StopLabAsync(string containerId);
    Task<List<ManagedContainer>> ListManagedContainersAsync();
    Task RemoveOrphanNetworksAsync();
}
