using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Abstractions;

public interface ILabRepository
{
    void Add(LabInstance lab);
    Task<LabInstance?> GetByIdAsync(Guid id);
    Task<List<LabInstance>> GetActiveByUserAsync(Guid userId);
    Task<int> CountActiveByUserAsync(Guid userId);
    Task SaveChangesAsync();
    Task<List<LabInstance>> GetExpiredRunningAsync(DateTime now);
    Task<List<LabInstance>> GetAllRunningAsync();
    Task<int> CountAllRunningAsync();

    /// <summary>The room of every running lab: a room with three labs is there three times.</summary>
    Task<List<Room>> GetRunningRoomsAsync();

    /// <summary>True while the other player of a duel still uses the same containers.</summary>
    Task<bool> AnyOtherRunningAsync(string containerId, Guid labId);
    Task<bool> AnyRunningInRoomAsync(Guid roomId);
    Task DeleteStoppedInRoomAsync(Guid roomId);
}
