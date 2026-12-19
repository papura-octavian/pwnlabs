using Microsoft.EntityFrameworkCore;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Infrastructure.Persistence.Repositories;

public class RoomRepository : IRoomRepository
{
    private readonly PwnlabsDbContext _db;

    public RoomRepository(PwnlabsDbContext db)
    {
        _db = db;
    }

    public async Task<List<Room>> GetPublishedAsync()
    {
        var rooms = await _db.Rooms
            .Include(r => r.Flags)
            .Where(r => r.IsPublished)
            .ToListAsync();

        return rooms.OrderBy(r => r.Category).ThenBy(r => r.Difficulty).ToList();
    }

    public async Task<Room?> GetPublishedBySlugAsync(string slug)
    {
        return await _db.Rooms
            .Include(r => r.Flags)
            .FirstOrDefaultAsync(r => r.Slug == slug && r.IsPublished);
    }

    public async Task<List<Room>> GetAllAsync()
    {
        return await _db.Rooms
            .Include(r => r.Flags)
            .ToListAsync();
    }

    public void Add(Room room)
    {
        _db.Rooms.Add(room);
    }

    public async Task SaveChangesAsync()
    {
        await _db.SaveChangesAsync();
    }
}

