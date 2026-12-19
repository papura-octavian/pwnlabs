using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Abstractions;

public interface ISolveRepository
{
    Task<bool> ExistsAsync(Guid userId, Guid roomId);
    void Add(Solve solve);
    Task SaveChangesAsync();
    Task<List<string>> GetSolvedRoomSlugsAsync(Guid userId);

    /// <summary>Ids of the flags of this room that the user has already found.</summary>
    Task<List<Guid>> GetCapturedFlagIdsAsync(Guid userId, Guid roomId);
    void AddCapture(FlagCapture capture);
}
