namespace Pwnlabs.Application.Abstractions;

public interface ILabOrchestrator
{
    Task<StartedLab> StartLabAsync(string image, int containerPort, Guid labId, Guid userId, string flag);
    Task StopLabAsync(string containerId);
    Task<List<ManagedContainer>> ListManagedContainersAsync();
    Task RemoveOrphanNetworksAsync();
}
