namespace Pwnlabs.Application.Abstractions;

public interface ILabOrchestrator
{
    Task<StartedLab> StartLabAsync(LabSpec spec);
    Task StopLabAsync(string containerId);
    Task<List<ManagedContainer>> ListManagedContainersAsync();
    Task RemoveOrphanNetworksAsync();
}
