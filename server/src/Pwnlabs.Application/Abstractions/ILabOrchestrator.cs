using System.Net;

namespace Pwnlabs.Application.Abstractions;

public interface ILabOrchestrator
{
    Task<StartedLab> StartLabAsync(LabSpec spec);
    Task StopLabAsync(string containerId);

    /// <summary>Adds a line to /tmp/pwnlabs-clock in the main container of a lab. A duel reads there that the
    /// session is paused ("pause", "resume") or longer ("add [seconds] [seconds until the lab stops]").</summary>
    Task TellRoomAsync(string containerId, string line);
    Task<List<ManagedContainer>> ListManagedContainersAsync();
    Task RemoveOrphanNetworksAsync();
    /// <summary>What the container printed, for the log of a room that does not start.</summary>
    Task<string> GetLogsAsync(string containerId);

    /// <summary>Runs solve.py inside the lab's closed network and returns what it printed.</summary>
    Task<string> RunSolverAsync(Guid labId, string solverImage, int roomPort, TimeSpan timeout, CancellationToken ct);
    Task<bool> ImageExistsAsync(string image);

    /// <summary>The machine the containers run on, as Docker sees it.</summary>
    Task<LabMachine> GetMachineAsync();

    /// <summary>The address the containers know their computer by; null when Docker has no usual network.</summary>
    Task<IPAddress?> GetBridgeAddressAsync();
}

/// <param name="DataFolder">Where Docker keeps the images, on that machine.</param>
public record LabMachine(long MemoryMb, int Processors, string DataFolder);
