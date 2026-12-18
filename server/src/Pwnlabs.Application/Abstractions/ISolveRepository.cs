using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Abstractions;

public interface ISolveRepository
{
    Task<bool> ExistsAsync(Guid userId, Guid roomId);
    void Add(Solve solve);
    Task SaveChangesAsync();
    Task<List<string>> GetSolvedRoomSlugsAsync(Guid userId);
}
