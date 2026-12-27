using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Domain.Entities;

/// <summary>One lesson or exam of a group: which rooms, and between what times.</summary>
public class Session
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required Guid GroupId { get; set; }
    public Group? Group { get; set; }
    public required string Name { get; set; }
    public SessionStatus Status { get; set; } = SessionStatus.Draft;
    public int DurationMinutes { get; set; }

    // An exam hides the hints of the rooms and the leaderboard, and allows one sign-in per student.
    public bool IsExam { get; set; }

    // Each student may open a Kali desktop in the browser.
    public bool HasDesktop { get; set; }

    // The most AI answers one student gets when a room answers through the key of the teacher; null for the usual number
    // of that teacher.
    public int? AiAnswersEach { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? OpenedAt { get; set; }

    // Set when the session opens; a pause and extra time for everyone move it.
    public DateTime? EndsAt { get; set; }
    public DateTime? PausedAt { get; set; }
    public DateTime? ClosedAt { get; set; }

    public List<SessionRoom> Rooms { get; set; } = [];
    public List<SessionExtension> Extensions { get; set; } = [];
    public List<SessionHint> Hints { get; set; } = [];
}

public class SessionRoom
{
    public required Guid SessionId { get; set; }
    public required Guid RoomId { get; set; }
    public Room? Room { get; set; }
    public int Order { get; set; }
}

/// <summary>Extra minutes for one student.</summary>
public class SessionExtension
{
    public required Guid SessionId { get; set; }
    public required Guid StudentId { get; set; }
    public int Minutes { get; set; }
}

/// <summary>A message from the teacher to the whole group.</summary>
public class SessionHint
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required Guid SessionId { get; set; }
    public required string Text { get; set; }
    public DateTime SentAt { get; set; } = DateTime.UtcNow;
}

/// <summary>One line of a student's log in a session.</summary>
public class SessionEvent
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required Guid SessionId { get; set; }
    public required Guid StudentId { get; set; }
    public required SessionEventType Type { get; set; }
    public Guid? RoomId { get; set; }
    public Room? Room { get; set; }

    // The title of the flag, or for a foreign flag the name of the student it belongs to.
    public string? Detail { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
}
