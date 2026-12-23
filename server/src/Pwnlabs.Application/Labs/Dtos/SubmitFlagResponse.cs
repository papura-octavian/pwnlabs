namespace Pwnlabs.Application.Labs.Dtos;

public record SubmitFlagResponse
{
    public bool Correct { get; init; }

    // The flag the submission matched; null when it matched none.
    public string? FlagKey { get; init; }
    public string? FlagTitle { get; init; }

    // The user had already found this flag before (nothing new was saved).
    public bool AlreadyFound { get; init; }

    // The user's progress in the room after this submission.
    public int FoundCount { get; init; }
    public int TotalCount { get; init; }
    public bool RoomCompleted { get; init; }

    // When the lab now stops, if this submission completed the room; otherwise null.
    public DateTime? LabExpiresAt { get; init; }
}
