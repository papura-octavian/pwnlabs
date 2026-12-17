using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Abstractions;

public interface ISolverepository
{
    Task<bool> ExistsAsync(Guid userId, Guid roomId);
    void Add(Solve solve);
    Task SaveChangesAsync();
}
