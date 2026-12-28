using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Server;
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
            .Where(VisibleTo(viewerId))
            .ToListAsync();

        return rooms.OrderBy(r => r.Category).ThenBy(r => r.Difficulty).ToList();
    }

    public async Task<Room?> GetPublishedBySlugAsync(string slug, Guid? viewerId = null)
    {
        return await _db.Rooms
            .Include(r => r.Flags)
            .Where(VisibleTo(viewerId))
            .FirstOrDefaultAsync(r => r.Slug == slug);
    }

    private Expression<Func<Room, bool>> VisibleTo(Guid? viewerId) => r =>
        r.IsPublished && r.Image != "" && viewerId != null
        && (r.OwnerId == viewerId || (r.OwnerId == null && _db.InstalledRooms.Any(i => i.TeacherId == viewerId && i.RoomId == r.Id)));

    public Task<List<InstalledRoom>> GetInstalledAsync(Guid teacherId) => _db.InstalledRooms
        .Include(i => i.Room!.Flags).Include(i => i.Next!.Flags)
        .Where(i => i.TeacherId == teacherId).ToListAsync();

    public Task<InstalledRoom?> GetInstalledByIdAsync(Guid id) =>
        _db.InstalledRooms.Include(i => i.Room!.Flags).FirstOrDefaultAsync(i => i.Id == id);

    public Task<List<InstalledRoom>> GetTestingModelAsync() =>
        _db.InstalledRooms.Where(i => i.AiTest == ModelTestStatus.Running).ToListAsync();

    public Task<bool> IsTestingAsync(Guid installedId, ChosenModel model) => _db.InstalledRooms.AnyAsync(i => i.Id == installedId
        && i.AiTest == ModelTestStatus.Running && i.NextAiModel == model.Name && i.NextAiWithKey == model.WithKey);

    public Task<ChosenModel?> GetChosenModelAsync(Guid teacherId, Room room) => _db.InstalledRooms
        .Where(i => i.TeacherId == teacherId && (i.RoomId == room.Id || (room.StoreSlug != null && i.Room!.StoreSlug == room.StoreSlug)))
        .Select(i => i.AiModel == null ? null : new ChosenModel(i.AiModel, i.AiWithKey)).FirstOrDefaultAsync();

    public Task<List<InstalledRoom>> GetWaitingForAsync(Guid roomId) =>
        _db.InstalledRooms.Where(i => i.NextRoomId == roomId).ToListAsync();

    public Task<List<Room>> GetVersionsAsync(string catalogSlug) => _db.Rooms.Include(r => r.Flags)
        .Where(r => r.OwnerId == null && (r.StoreSlug == catalogSlug || (r.StoreSlug == null && r.Slug == catalogSlug)))
        .OrderByDescending(r => r.Version).ToListAsync();

    public Task<List<Room>> GetUnusedAsync() => _db.Rooms
        .Where(r => r.OwnerId == null && r.StoreSlug != null && r.Image != "" && r.BuildStatus != RoomBuildStatus.Building
            && !_db.InstalledRooms.Any(i => i.RoomId == r.Id || i.NextRoomId == r.Id)
            && !_db.LabInstances.Any(l => l.RoomId == r.Id && l.Status == LabStatus.Running)
            && !_db.Sessions.Any(s => s.Status != SessionStatus.Closed && s.Rooms.Any(x => x.RoomId == r.Id)))
        .ToListAsync();

    public async Task<List<HeavyRoom>> GetHeaviestRoomsAsync(int most)
    {
        var rooms = await _db.Rooms
            .Where(r => r.IsPublished && r.Image != "" && r.UsualMemoryMb != null)
            .GroupBy(r => new { r.OwnerId, Name = r.StoreSlug ?? r.Slug })
            .Select(g => new { g.Key.OwnerId, Title = g.Max(r => r.Title)!, MemoryMb = g.Max(r => r.UsualMemoryMb!.Value / r.Players) })
            .OrderByDescending(r => r.MemoryMb).ThenBy(r => r.Title).Take(most).ToListAsync();
        return rooms.Select(r => new HeavyRoom(r.Title, r.MemoryMb, r.OwnerId)).ToList();
    }

    public async Task<List<RoomModelUse>> GetModelUseAsync()
    {
        var ready = await _db.Rooms.Where(r => r.IsPublished && r.Image != "" && r.UsesAi)
            .Select(r => new
            {
                Name = r.StoreSlug ?? r.Slug, r.AiModel,
                Teachers = _db.InstalledRooms.Where(i => i.RoomId == r.Id).Select(i => new { i.AiModel, i.AiWithKey, i.NextAiModel, i.NextAiWithKey }).ToList()
            }).ToListAsync();

        return ready.SelectMany(r => r.Teachers.SelectMany(t => new[] { t.AiWithKey ? null : t.AiModel, t.NextAiWithKey ? null : t.NextAiModel }).OfType<string>()
                .Concat(r.Teachers.Count == 0 || r.Teachers.Any(t => t.AiModel is null) ? new[] { r.AiModel } : [])
                .Select(model => new RoomModelUse(r.Name, model)))
            .Distinct().ToList();
    }

    public void Add(InstalledRoom installed) => _db.InstalledRooms.Add(installed);

    public void Remove(InstalledRoom installed) => _db.InstalledRooms.Remove(installed);

    public async Task MoveStarAsync(Guid userId, Guid fromRoomId, Guid toRoomId)
    {
        if (await _db.StarredRooms.Where(s => s.UserId == userId && s.RoomId == fromRoomId).ExecuteDeleteAsync() > 0)
        {
            await StarAsync(userId, toRoomId);
        }
    }

    public Task<Room?> GetByIdAsync(Guid id) => _db.Rooms.Include(r => r.Flags).FirstOrDefaultAsync(r => r.Id == id);

    public Task<List<Room>> GetByOwnerAsync(Guid teacherId) =>
        _db.Rooms.Include(r => r.Flags).Where(r => r.OwnerId == teacherId).OrderBy(r => r.Title).ToListAsync();

    public Task<List<Room>> GetBuildingAsync() => _db.Rooms.Where(r => r.BuildStatus == RoomBuildStatus.Building).ToListAsync();

    public Task<List<string>> GetStarredSlugsAsync(Guid userId) =>
        _db.StarredRooms.Where(s => s.UserId == userId).Select(s => s.Room!.Slug).ToListAsync();

    // In one statement, so two clicks at the same moment cannot meet on the key.
    public Task StarAsync(Guid userId, Guid roomId) => _db.Database.ExecuteSqlAsync(
        $"""INSERT INTO "StarredRooms" ("UserId", "RoomId") VALUES ({userId}, {roomId}) ON CONFLICT DO NOTHING""");

    public Task UnstarAsync(Guid userId, Guid roomId) =>
        _db.StarredRooms.Where(s => s.UserId == userId && s.RoomId == roomId).ExecuteDeleteAsync();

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

