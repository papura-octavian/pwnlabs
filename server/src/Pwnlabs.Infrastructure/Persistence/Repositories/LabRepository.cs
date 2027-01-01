using Microsoft.EntityFrameworkCore;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Infrastructure.Persistence.Repositories;

public class LabRepository : ILabRepository
{
    private readonly PwnlabsDbContext _db;

    public LabRepository(PwnlabsDbContext db)
    {
        _db = db;
    }

    public void Add(LabInstance lab)
    {
        _db.LabInstances.Add(lab);
    }

    public async Task<LabInstance?> GetByIdAsync(Guid id)
    {
        return await _db.LabInstances
            .Include(l => l.Room)
            .Include(l => l.Flags)
                .ThenInclude(f => f.RoomFlag)
            .FirstOrDefaultAsync(l => l.Id == id);
    }

    public async Task<List<LabInstance>> GetActiveByUserAsync(Guid userId)
    {
        return await _db.LabInstances
            .Include(l => l.Room)
            .Include(l => l.Session).ThenInclude(s => s!.Extensions)
            .Include(l => l.Flags)
            .Where(l => l.UserId == userId && l.Status == LabStatus.Running)
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync();
    }

    public async Task<int> CountActiveByUserAsync(Guid userId)
    {
        return await _db.LabInstances.CountAsync(l => l.UserId == userId && l.Status == LabStatus.Running);
    }

    public async Task SaveChangesAsync()
    {
        await _db.SaveChangesAsync();
    }

    public async Task<List<LabInstance>> GetExpiredRunningAsync(DateTime now)
    {
        return await _db.LabInstances
            .Include(l => l.Room)
            .Where(l => l.Status == LabStatus.Running && l.ExpiresAt <= now
                && (l.Session == null || l.Session.Status != SessionStatus.Paused))
            .ToListAsync();
    }

    public async Task<List<LabInstance>> GetAllRunningAsync()
    {
        return await _db.LabInstances
            .Where(l => l.Status == LabStatus.Running)
            .ToListAsync();
    }

    public Task<bool> AnyOtherRunningAsync(string containerId, Guid labId) =>
        _db.LabInstances.AnyAsync(l => l.ContainerId == containerId && l.Id != labId && l.Status == LabStatus.Running);

    public Task<bool> AnyRunningInRoomAsync(Guid roomId) =>
        _db.LabInstances.AnyAsync(l => l.RoomId == roomId && l.Status == LabStatus.Running);

    public Task DeleteStoppedInRoomAsync(Guid roomId) =>
        _db.LabInstances.Where(l => l.RoomId == roomId && l.Status != LabStatus.Running).ExecuteDeleteAsync();

    public async Task<int> CountAllRunningAsync()
    {
        return await _db.LabInstances.CountAsync(lab => lab.Status == LabStatus.Running);
    }

    public Task<List<Room>> GetRunningRoomsAsync() =>
        _db.LabInstances.AsNoTracking().Where(l => l.Status == LabStatus.Running).Select(l => l.Room!).ToListAsync();

}
