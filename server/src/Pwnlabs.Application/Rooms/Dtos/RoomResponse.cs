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

    /// <summary>True for a room with several open ports. They are not named here, because finding them is a part of the room.</summary>
    public bool IsMachine { get; init; }

    /// <summary>True when the room talks to the AI model of the server.</summary>
    public bool UsesAi { get; init; }

    /// <summary>A machine of the room has root inside itself, so it is less closed than other labs. For teachers.</summary>
    public bool NeedsRoot { get; init; }

    /// <summary>What one lab of the room takes from the server, for teachers; null for a student.</summary>
    public RoomResourcesResponse? Resources { get; init; }

    /// <summary>How the room was tested, for a teacher's own room; null for the rooms of the server.</summary>
    public string? Verification { get; init; }

    /// <summary>The name of the room in the store, for a teacher; null for a room they made and for a student.</summary>
    public string? StoreSlug { get; init; }

    /// <summary>When the teacher installed the room, or made it; null for a student.</summary>
    public DateTime? Added { get; init; }

    /// <summary>For teachers; null for a student.</summary>
    public int? Version { get; init; }

    /// <summary>The account the player is given in the room, or null if the room has none.</summary>
    public RoomAccountResponse? StartingAccount { get; init; }

    /// <summary>Students see only how many flags there are. In <see cref="Flags"/> a student then gets the ones they found.</summary>
    public bool HiddenFlags { get; init; }

    /// <summary>The flags hidden in the room, in order (title and hint only, never a value).</summary>
    public List<RoomFlagResponse> Flags { get; init; } = [];
}

/// <param name="MemoryMb">Memory a lab really used when the room was measured; null when nobody measured it.</param>
/// <param name="MaxMemoryMb">The limit of all its containers together.</param>
/// <param name="MaxCpu">Processor cores all its containers may use together.</param>
public record RoomResourcesResponse(int? MemoryMb, int MaxMemoryMb, double MaxCpu);

public record RoomAccountResponse(string Username, string Password);

public record RoomFlagResponse(string Key, string Title, string Hint);
