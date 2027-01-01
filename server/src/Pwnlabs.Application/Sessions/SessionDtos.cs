using System.ComponentModel.DataAnnotations;
using Pwnlabs.Application.Ai;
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
    // Below zero: time is taken away. A year is more than any session needs, and keeps the dates valid.
    [Range(-525_600, 525_600)]
    public int Minutes { get; init; }

    // Null: the time of the whole group.
    public Guid? StudentId { get; init; }
}

/// <param name="LabId">Null: all the labs that run in the session.</param>
public record ExtendLabsRequest(Guid? LabId);

public record DesktopRequest(bool On);

public record AiAnswersRequest([Range(SaveAiKeyRequest.FewestAnswers, SaveAiKeyRequest.MostAnswers)] int AnswersEach);

public record AiCheckRequest
{
    [Required]
    [MaxLength(1000)]
    public List<string> Rooms { get; init; } = [];
}

public record HintRequest
{
    [Required]
    [StringLength(500, MinimumLength = 1)]
    public string Text { get; init; } = string.Empty;
}

/// <param name="Solved">How many students solved each room, in the order of the rooms.</param>
public record SessionSummary(Guid Id, string Name, Guid GroupId, string GroupName, string Status, bool IsExam,
    int DurationMinutes, int RoomCount, DateTime CreatedAt, DateTime? OpenedAt, DateTime? EndsAt, DateTime? ClosedAt,
    int StudentCount, List<int> Solved);

public record HintResponse(string Text, DateTime SentAt);

/// <param name="Flags">The titles of the flags, in order.</param>
public record BoardRoom(string Slug, string Title, string Difficulty, int Points, bool NeedsKali, List<string> Flags);

/// <param name="Found">Flags found in each room, in the order of the rooms.</param>
public record BoardRow(Guid StudentId, string Name, int Points, List<int> Found);

/// <summary>One flag on the timeline. Room and Flag are positions in <see cref="SessionBoard.Rooms"/> and <see cref="BoardRoom.Flags"/>.</summary>
public record FoundFlag(int Room, int Flag, DateTime At);

/// <summary>A flag that belongs to another student.</summary>
public record CopiedFlag(DateTime At, string From);

/// <summary>One lab from its start to its stop. EndedAt is null while it runs.</summary>
public record RoomVisit(int Room, DateTime StartedAt, DateTime? EndedAt, List<DateTime> WrongAt, List<CopiedFlag> Copied);

/// <summary>What the teacher sees next to a student, on top of the leaderboard.</summary>
/// <param name="StartedAt">When the student started a first lab.</param>
/// <param name="LabStopsAt">Set once the room of the running lab is solved: such a lab stops early.</param>
/// <param name="HasScreen">The student has a Kali desktop running, which the teacher can watch.</param>
/// <param name="OtherDevicesAt">In an exam: when the student signed in while another device was signed in.</param>
public record StudentState(Guid StudentId, string? RunningRoom, DateTime? LastActivityAt, bool IsIdle, int WrongFlags,
    List<string> FlagsFrom, int ExtraMinutes, DateTime? StartedAt, List<FoundFlag> Found, DateTime? LabStopsAt, bool HasScreen,
    List<RoomVisit> Visits, List<DateTime> OtherDevicesAt, List<RunningLab> Labs);

/// <param name="Room">Its position in <see cref="SessionBoard.Rooms"/>.</param>
/// <param name="CanGetMinutes">What one press of "Add time" gives it. 0: it already runs until the session ends.</param>
/// <param name="StopsEarly">The room is solved, so the lab stops soon.</param>
public record RunningLab(Guid Id, int Room, DateTime StopsAt, int CanGetMinutes, bool StopsEarly);

/// <param name="LabExtendMinutes">What one press of "Add time" gives a lab; 0 when the server does not offer it.</param>
public record SessionBoard(SessionSummary Session, DateTime? PausedAt, DateTime? ClosedAt, List<BoardRoom> Rooms, List<BoardRow> Rows,
    List<StudentState> Students, List<HintResponse> Hints, int LabExtendMinutes);

/// <param name="Tried">The student started a lab in this room at least once.</param>
public record StudentRoom(string Slug, string Title, string Category, string Difficulty, int Points, int FoundFlags, int TotalFlags,
    bool NeedsKali, bool Tried);

/// <param name="Leaderboard">Null during an exam.</param>
public record StudentSession(Guid Id, string Name, string Status, bool IsExam, bool HasDesktop, DateTime? EndsAt, DateTime? PausedAt,
    DateTime? ClosedAt, List<StudentRoom> Rooms, List<HintResponse> Hints, List<BoardRow>? Leaderboard);

/// <param name="AiAnswers">What this student got in the session, for a room that answers through the key of the teacher. Null when nothing is counted.</param>
public record StudentSessionRoom(Guid SessionId, string SessionName, string Status, bool HasDesktop, RoomResponse Room, RoomProgressResponse Progress,
    AiAnswers? AiAnswers);

public record LogEntry(DateTime At, string Type, string? Room, string? Detail);
