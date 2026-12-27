using Microsoft.EntityFrameworkCore;
using Pwnlabs.Application.Ai;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Infrastructure.Persistence.Repositories;

public class AiRepository(PwnlabsDbContext db) : IAiRepository
{
    public Task<TeacherAiKey?> GetKeyAsync(Guid teacherId) => db.TeacherAiKeys.AsNoTracking().FirstOrDefaultAsync(k => k.TeacherId == teacherId);

    public async Task SaveKeyAsync(TeacherAiKey key)
    {
        var saved = await db.TeacherAiKeys.FindAsync(key.TeacherId);
        if (saved is null) db.TeacherAiKeys.Add(key);
        else db.Entry(saved).CurrentValues.SetValues(key);
        await db.SaveChangesAsync();
    }

    public Task DeleteKeyAsync(Guid teacherId) => db.TeacherAiKeys.Where(k => k.TeacherId == teacherId).ExecuteDeleteAsync();

    public Task<AiSession?> GetSessionAsync(Guid sessionId) =>
        db.Sessions.Where(s => s.Id == sessionId).Select(s => new AiSession(s.Status, s.AiAnswersEach)).FirstOrDefaultAsync();

    public Task<int> CountAsync(Guid sessionId, Guid studentId) =>
        db.AiUses.Where(u => u.SessionId == sessionId && u.UserId == studentId).SumAsync(u => u.Answers);

    public Task<int> CountSinceAsync(Guid teacherId, DateOnly since) =>
        db.AiUses.Where(u => u.TeacherId == teacherId && u.Day >= since).SumAsync(u => u.Answers);

    // In one statement, so two answers at the same moment both count.
    public Task AddUseAsync(Guid teacherId, Guid userId, Guid? sessionId, int answers)
    {
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        return db.Database.ExecuteSqlAsync($"""
            INSERT INTO "AiUses" ("Id", "TeacherId", "UserId", "SessionId", "Day", "Answers")
            VALUES ({Guid.CreateVersion7()}, {teacherId}, {userId}, {sessionId}, {day}, {answers})
            ON CONFLICT ("TeacherId", "UserId", "SessionId", "Day") DO UPDATE SET "Answers" = "AiUses"."Answers" + EXCLUDED."Answers"
            """);
    }
}
