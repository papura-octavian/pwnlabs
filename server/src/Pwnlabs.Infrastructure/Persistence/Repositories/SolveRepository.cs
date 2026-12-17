using Microsoft.EntityFrameworkCore;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Infrastructure.Persistence.Repositories;

public class SolveRepository : ISolveRepository
{
    private readonly PwnlabsDbContext _db;

    public SolveRepository(PwnlabsDbContext db)
    {
        _db = db;
    }

    public async Task<bool> ExistsAsync(Guid userId, Guid roomId)
    {
        return await _db.Solves.AnyAsync(s => s.UserId == userId && s.RoomId == roomId);
    }

    public void Add(Solve solve)
    {
        _db.Solves.Add(solve);
    }

    public async Task SaveChangesAsync()
    {
        await _db.SaveChangesAsync();
    }
}
