using Microsoft.EntityFrameworkCore;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Infrastructure.Persistence.Repositories;

public class RoomRepository : IRoomRepository
{
    private readonly PwnlabsDbContext _db;

    public RoomRepository(PwnlabsDbContext db)
    {
        _db = db;
    }

    public async Task<List<Room>> GetPublishedAsync(Guid? viewerId = null)
    {
        var rooms = await _db.Rooms
            .Include(r => r.Flags)
            .Where(r => r.IsPublished && (r.OwnerId == null || (r.OwnerId == viewerId && r.Image != "")))
            .ToListAsync();

        return rooms.OrderBy(r => r.Category).ThenBy(r => r.Difficulty).ToList();
    }

    public async Task<Room?> GetPublishedBySlugAsync(string slug, Guid? viewerId = null)
    {
        return await _db.Rooms
            .Include(r => r.Flags)
            .FirstOrDefaultAsync(r => r.Slug == slug && r.IsPublished
                && (r.OwnerId == null || (r.OwnerId == viewerId && r.Image != "")));
    }

    public async Task<List<Room>> GetAllAsync()
    {
        return await _db.Rooms
            .Include(r => r.Flags)
            .Where(r => r.OwnerId == null)
            .ToListAsync();
    }

    public Task<Room?> GetByIdAsync(Guid id) => _db.Rooms.Include(r => r.Flags).FirstOrDefaultAsync(r => r.Id == id);

    public Task<List<Room>> GetByOwnerAsync(Guid teacherId) =>
        _db.Rooms.Include(r => r.Flags).Where(r => r.OwnerId == teacherId).OrderBy(r => r.Title).ToListAsync();

    public Task<List<Room>> GetBuildingAsync() => _db.Rooms.Where(r => r.BuildStatus == RoomBuildStatus.Building).ToListAsync();

    public void Remove(Room room) => _db.Rooms.Remove(room);

    public void Add(Room room)
    {
        _db.Rooms.Add(room);
    }

    public async Task SaveChangesAsync()
    {
        await _db.SaveChangesAsync();
    }
}

