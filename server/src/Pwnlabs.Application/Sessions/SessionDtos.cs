using System.ComponentModel.DataAnnotations;
using Pwnlabs.Application.Labs.Dtos;
using Pwnlabs.Application.Rooms.Dtos;

namespace Pwnlabs.Application.Sessions;

public record SessionRequest
{
    [Required]
    public Guid GroupId { get; init; }

    [Required]
    [StringLength(80, MinimumLength = 1)]
    public string Name { get; init; } = string.Empty;

    // The longest one is a setting: SessionOptions.MaxDurationMinutes.
    [Range(5, int.MaxValue)]
    public int DurationMinutes { get; init; }
    public bool IsExam { get; init; }
    public bool HasDesktop { get; init; }

    [Required]
    [MinLength(1)]
    public List<string> Rooms { get; init; } = [];
}

public record ExtendRequest
{
    [Range(1, 240)]
    public int Minutes { get; init; }

    // Null: extra time for the whole group.
    public Guid? StudentId { get; init; }
}

public record HintRequest
{
    [Required]
    [StringLength(500, MinimumLength = 1)]
    public string Text { get; init; } = string.Empty;
}

public record SessionSummary(Guid Id, string Name, Guid GroupId, string GroupName, string Status, bool IsExam,
    int DurationMinutes, int RoomCount, DateTime CreatedAt, DateTime? OpenedAt, DateTime? EndsAt);

public record HintResponse(string Text, DateTime SentAt);

/// <param name="Flags">The titles of the flags, in order.</param>
public record BoardRoom(string Slug, string Title, int Points, List<string> Flags);

/// <param name="Found">Flags found in each room, in the order of the rooms.</param>
public record BoardRow(Guid StudentId, string Name, int Points, List<int> Found);

/// <summary>One flag on the timeline. Room and Flag are positions in <see cref="SessionBoard.Rooms"/> and <see cref="BoardRoom.Flags"/>.</summary>
public record FoundFlag(int Room, int Flag, DateTime At);

/// <summary>What the teacher sees next to a student, on top of the leaderboard.</summary>
/// <param name="StartedAt">When the student started a first lab.</param>
/// <param name="LabStopsAt">Set once the room of the running lab is solved: such a lab stops early.</param>
/// <param name="HasScreen">The student has a Kali desktop running, which the teacher can watch.</param>
public record StudentState(Guid StudentId, string? RunningRoom, DateTime? LastActivityAt, bool IsIdle, int WrongFlags,
    List<string> FlagsFrom, int ExtraMinutes, DateTime? StartedAt, List<FoundFlag> Found, DateTime? LabStopsAt, bool HasScreen);

public record SessionBoard(SessionSummary Session, DateTime? PausedAt, DateTime? ClosedAt, List<BoardRoom> Rooms, List<BoardRow> Rows,
    List<StudentState> Students, List<HintResponse> Hints);

public record StudentRoom(string Slug, string Title, string Category, string Difficulty, int Points, int FoundFlags, int TotalFlags,
    bool NeedsKali);

/// <param name="Leaderboard">Null during an exam.</param>
public record StudentSession(Guid Id, string Name, string Status, bool IsExam, bool HasDesktop, DateTime? EndsAt, DateTime? PausedAt,
    List<StudentRoom> Rooms, List<HintResponse> Hints, List<BoardRow>? Leaderboard);

public record StudentSessionRoom(Guid SessionId, string SessionName, string Status, bool HasDesktop, RoomResponse Room, RoomProgressResponse Progress);

public record LogEntry(DateTime At, string Type, string? Room, string? Detail);

/// <summary>Can this server carry the session? Checked before the lesson.</summary>
public record ServerCheck(int StudentCount, int LabLimit, int LabsRunning, long MemoryNeededMb, long MemoryTotalMb, List<string> MissingRooms,
    int? DesktopLimit);
