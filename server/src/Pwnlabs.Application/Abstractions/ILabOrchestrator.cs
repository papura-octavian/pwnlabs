namespace Pwnlabs.Application.Abstractions;

public interface ILabOrchestrator
{
    Task<StartedLab> StartLabAsync(LabSpec spec);
    Task StopLabAsync(string containerId);
    Task<List<ManagedContainer>> ListManagedContainersAsync();
    Task RemoveOrphanNetworksAsync();
    /// <summary>What the container printed, for the log of a room that does not start.</summary>
    Task<string> GetLogsAsync(string containerId);

    /// <summary>Runs solve.py inside the lab's closed network and returns what it printed.</summary>
    Task<string> RunSolverAsync(Guid labId, string solverImage, int roomPort, TimeSpan timeout, CancellationToken ct);
    Task<bool> ImageExistsAsync(string image);

    /// <summary>Memory of the machine the containers run on.</summary>
    Task<long> GetTotalMemoryMbAsync();
}
