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

    public async Task<bool> ExistsAsync(Guid userId, Guid roomId, Guid? sessionId = null)
    {
        return await _db.Solves.AnyAsync(s => s.UserId == userId && s.RoomId == roomId && s.SessionId == sessionId);
    }

    public void Add(Solve solve)
    {
        _db.Solves.Add(solve);
    }

    public async Task SaveChangesAsync()
    {
        await _db.SaveChangesAsync();
    }

    public async Task<List<string>> GetSolvedRoomSlugsAsync(Guid userId)
    {
        return await _db.Solves.Where(s => s.UserId == userId && s.SessionId == null)
            .Select(s => s.Room!.Slug)
            .ToListAsync();
    }

    public async Task<List<Guid>> GetCapturedFlagIdsAsync(Guid userId, Guid roomId, Guid? sessionId = null)
    {
        return await _db.FlagCaptures
            .Where(c => c.UserId == userId && c.RoomFlag!.RoomId == roomId && c.SessionId == sessionId)
            .Select(c => c.RoomFlagId)
            .ToListAsync();
    }

    public void AddCapture(FlagCapture capture)
    {
        _db.FlagCaptures.Add(capture);
    }
}
