namespace Pwnlabs.Application.Abstractions;

public interface ILabOrchestrator
{
    Task<StartedLab> StartLabAsync(LabSpec spec);
    Task StopLabAsync(string containerId);
    Task<List<ManagedContainer>> ListManagedContainersAsync();
    Task RemoveOrphanNetworksAsync();
    Task<bool> ImageExistsAsync(string image);

    /// <summary>Memory of the machine the containers run on.</summary>
    Task<long> GetTotalMemoryMbAsync();
}
