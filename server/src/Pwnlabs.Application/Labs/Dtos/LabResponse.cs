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
}