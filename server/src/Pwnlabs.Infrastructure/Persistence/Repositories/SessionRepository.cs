using Microsoft.EntityFrameworkCore;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Infrastructure.Persistence.Repositories;

public class SessionRepository(PwnlabsDbContext db) : ISessionRepository
{
    public void Add(Session session) => db.Sessions.Add(session);
    public void Remove(Session session) => db.Sessions.Remove(session);
    public void AddEvent(SessionEvent entry) => db.SessionEvents.Add(entry);
    public Task SaveChangesAsync() => db.SaveChangesAsync();

    public Task<List<Session>> GetByTeacherAsync(Guid teacherId) =>
        db.Sessions.Include(s => s.Group).ThenInclude(g => g!.Students).Include(s => s.Rooms).AsSplitQuery()
            .Where(s => s.Group!.TeacherId == teacherId)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync();

    public Task<List<RoomSolves>> CountSolvesAsync(Guid teacherId) =>
        db.Solves.Where(s => s.SessionId != null && s.Session!.Group!.TeacherId == teacherId)
            .GroupBy(s => new { s.SessionId, s.RoomId })
            .Select(g => new RoomSolves(g.Key.SessionId!.Value, g.Key.RoomId, g.Count()))
            .ToListAsync();

    public Task<Session?> GetAsync(Guid teacherId, Guid sessionId) =>
        Full().FirstOrDefaultAsync(s => s.Id == sessionId && s.Group!.TeacherId == teacherId);

    public Task<List<Session>> GetForStudentAsync(Guid studentId) =>
        ForStudent(studentId).OrderByDescending(s => s.OpenedAt).ToListAsync();

    public Task<Session?> GetForStudentAsync(Guid studentId, Guid sessionId) =>
        ForStudent(studentId).FirstOrDefaultAsync(s => s.Id == sessionId);

    public Task<List<TriedRoom>> GetTriedRoomsAsync(Guid studentId) =>
        db.SessionEvents.Where(e => e.StudentId == studentId && e.Type == SessionEventType.LabStarted && e.RoomId != null)
            .Select(e => new TriedRoom(e.SessionId, e.RoomId!.Value))
            .Distinct()
            .ToListAsync();

    public Task<List<Session>> GetOpenAsync() => Full().Where(s => s.Status == SessionStatus.Open).ToListAsync();

    public Task<List<Session>> GetOthersAtWorkAsync(Guid sessionId) => Full().AsNoTracking()
        .Where(s => s.Id != sessionId && (s.Status == SessionStatus.Open || s.Status == SessionStatus.Paused)).ToListAsync();

    public Task<List<Session>> GetOpenExamsAsync(Guid groupId) =>
        db.Sessions.AsNoTracking().Include(s => s.Group).Where(s => s.GroupId == groupId && s.IsExam
            && (s.Status == SessionStatus.Open || s.Status == SessionStatus.Paused)).ToListAsync();

    public Task<List<FlagCapture>> GetCapturesAsync(Guid sessionId) =>
        db.FlagCaptures.AsNoTracking().Where(c => c.SessionId == sessionId).ToListAsync();

    public Task<List<LabInstance>> GetRunningLabsAsync(Guid sessionId) =>
        db.LabInstances.Include(l => l.Room)
            .Where(l => l.SessionId == sessionId && l.Status == LabStatus.Running).ToListAsync();

    public Task<List<SessionEvent>> GetEventsAsync(Guid sessionId, Guid? studentId = null) =>
        db.SessionEvents.AsNoTracking().Include(e => e.Room)
            .Where(e => e.SessionId == sessionId && (studentId == null || e.StudentId == studentId))
            .OrderBy(e => e.At)
            .ToListAsync();

    public Task<User?> FindFlagOwnerAsync(Guid sessionId, string flagHash, Guid exceptUserId) =>
        db.LabFlags
            .Where(f => f.FlagHash == flagHash && f.LabInstance!.SessionId == sessionId && f.LabInstance.UserId != exceptUserId)
            .Select(f => f.LabInstance!.User)
            .FirstOrDefaultAsync();

    private IQueryable<Session> ForStudent(Guid studentId) =>
        Full().Where(s => s.Status != SessionStatus.Draft && s.Group!.Students.Any(u => u.Id == studentId));

    // Several queries instead of one: students x rooms x hints would multiply the rows.
    private IQueryable<Session> Full() =>
        db.Sessions
            .Include(s => s.Group).ThenInclude(g => g!.Students)
            .Include(s => s.Rooms).ThenInclude(r => r.Room).ThenInclude(r => r!.Flags)
            .Include(s => s.Extensions)
            .Include(s => s.Hints)
            .AsSplitQuery();
}
