using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Abstractions;

public interface ISolveRepository
{
    Task<bool> ExistsAsync(Guid userId, Guid roomId, Guid? sessionId = null);
    void Add(Solve solve);
    Task SaveChangesAsync();
    Task<List<string>> GetSolvedRoomSlugsAsync(Guid userId);

    /// <summary>Ids of the flags of this room that the user has already found, in the session or outside sessions.</summary>
    Task<List<Guid>> GetCapturedFlagIdsAsync(Guid userId, Guid roomId, Guid? sessionId = null);
    void AddCapture(FlagCapture capture);
}
