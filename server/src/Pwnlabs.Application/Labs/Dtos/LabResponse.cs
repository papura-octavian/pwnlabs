namespace Pwnlabs.Application.Labs.Dtos;

public record LabResponse
{
    public Guid Id { get; init; }
    public string Url { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string RoomSlug { get; init; } = string.Empty;
    public string RoomTitle { get; init; } = string.Empty;
    public Guid? SessionId { get; init; }
    public string? SessionName { get; init; }

    // Kali in the browser can be opened now for this lab.
    public bool HasDesktop { get; init; }
    public bool NeedsKali { get; init; }

    // The room has several open ports, which only the Kali of pwnlabs reaches.
    public bool IsMachine { get; init; }

    // Known only in the list of labs: what the user has found in this room so far.
    public int FoundFlags { get; init; }
    public int TotalFlags { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime ExpiresAt { get; init; }

    // Null when no time can ever be added: a duel, or a lab that stops because it is solved.
    public LabExtension? Extension { get; init; }
}

/// <param name="Minutes">What the lab would get now. 0: it already runs until the session ends.</param>
/// <param name="Left">How many more times the student can add time. Null for a teacher who tries a room: no limit.</param>
/// <param name="AnyTime">The first time is free to use at any moment; the others wait for the last minutes.</param>
/// <param name="WindowMinutes">How many minutes before the end those others can be used.</param>
/// <param name="UntilSessionEnds">The session ends before the full time is over.</param>
public record LabExtension(int Minutes, int? Left, bool AnyTime, int WindowMinutes, bool UntilSessionEnds);
