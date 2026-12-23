namespace Pwnlabs.Application.Rooms.Dtos;

public record RoomResponse
{
    public string Slug { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;

    /// <summary>What the room is about, for teachers; null for a student and for a room that does not say.</summary>
    public string? Topic { get; init; }

    public string Difficulty { get; init; } = string.Empty;
    public int Points { get; init; }

    /// <summary>2 for a duel.</summary>
    public int Players { get; init; }

    /// <summary>False when a browser is enough to solve the room.</summary>
    public bool NeedsKali { get; init; }

    /// <summary>True when the room talks to the AI model of the server.</summary>
    public bool UsesAi { get; init; }

    /// <summary>How the room was tested, for a teacher's own room; null for the rooms of the server.</summary>
    public string? Verification { get; init; }

    /// <summary>The account the player is given in the room, or null if the room has none.</summary>
    public RoomAccountResponse? StartingAccount { get; init; }

    /// <summary>The flags hidden in the room, in order (title and hint only, never a value).</summary>
    public List<RoomFlagResponse> Flags { get; init; } = [];
}

public record RoomAccountResponse(string Username, string Password);

public record RoomFlagResponse(string Key, string Title, string Hint);
