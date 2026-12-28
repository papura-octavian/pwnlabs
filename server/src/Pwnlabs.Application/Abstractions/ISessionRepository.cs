using Pwnlabs.Application.Ai;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Abstractions;

public interface ISessionRepository
{
    void Add(Session session);
    void Remove(Session session);
    void AddEvent(SessionEvent entry);
    Task SaveChangesAsync();

    Task<List<Session>> GetByTeacherAsync(Guid teacherId);

    /// <summary>How many students solved each room, in all the sessions of this teacher.</summary>
    Task<List<RoomSolves>> CountSolvesAsync(Guid teacherId);

    /// <summary>With group, students, rooms and flags. Null when it belongs to another teacher.</summary>
    Task<Session?> GetAsync(Guid teacherId, Guid sessionId);

    /// <summary>The sessions of the student's group, without the drafts.</summary>
    Task<List<Session>> GetForStudentAsync(Guid studentId);
    Task<Session?> GetForStudentAsync(Guid studentId, Guid sessionId);

    /// <summary>The rooms where this student started a lab.</summary>
    Task<List<TriedRoom>> GetTriedRoomsAsync(Guid studentId);

    /// <summary>Open sessions of every teacher, for the background worker.</summary>
    Task<List<Session>> GetOpenAsync();

    /// <summary>The other sessions of every teacher that take a part of the server now: open or paused.</summary>
    Task<List<Session>> GetOthersAtWorkAsync(Guid sessionId);

    /// <summary>The exams of a group that are open or paused, with the group.</summary>
    Task<List<Session>> GetOpenExamsAsync(Guid groupId);

    Task<List<FlagCapture>> GetCapturesAsync(Guid sessionId);
    Task<List<LabInstance>> GetRunningLabsAsync(Guid sessionId);
    Task<List<SessionEvent>> GetEventsAsync(Guid sessionId, Guid? studentId = null);

    /// <summary>The other student of the session whose lab generated this flag, if there is one.</summary>
    Task<User?> FindFlagOwnerAsync(Guid sessionId, string flagHash, Guid exceptUserId);
}

public record RoomSolves(Guid SessionId, Guid RoomId, int Students);
public record TriedRoom(Guid SessionId, Guid RoomId);

/// <summary>Tells the open pages of a session that something changed, so they load it again.</summary>
public interface ISessionNotifier
{
    Task ChangedAsync(Session session);

    /// <summary>Shows a message from the teacher to the class at once, wherever the students are.</summary>
    Task MessageAsync(Session session, SessionHint hint);

    /// <summary>Tells one student how many AI answers they got, after each one.</summary>
    Task AnswersAsync(Guid studentId, Guid sessionId, AiAnswers answers);
}
