using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Desktops;

public interface IDesktopRepository
{
    void Add(Desktop desktop);
    void Remove(Desktop desktop);
    Task<Desktop?> GetByUserAsync(Guid userId);
    Task<List<Desktop>> GetAllAsync(Guid? sessionId = null);
    Task<int> CountAsync();
    Task SaveChangesAsync();
}

public record StartedDesktop(int ScreenPort, int WatchPort);

public interface IDesktopOrchestrator
{
    Task<StartedDesktop> StartAsync(Guid desktopId);
    Task StopAsync(Guid desktopId);
    Task<List<Guid>> GetRunningAsync();

    /// <summary>Lets the desktop reach the student's side of a lab under this host name, and nothing else of it.</summary>
    /// <param name="ports">The ports it sees, under their own numbers. Empty: only roomPort, as http://&lt;hostName&gt;.</param>
    Task LinkAsync(Guid desktopId, LabInstance lab, string hostName, int roomPort, IReadOnlyList<int> ports);
    Task UnlinkAsync(Guid labId);
}
