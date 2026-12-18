namespace Pwnlabs.Application.Rooms.Dtos;

public record RoomResponse
{
    public string Slug { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string Difficulty { get; init; } = string.Empty;
    public int Points { get; init; }

    /// <summary>The account the player is given in the room, or null if the room has none.</summary>
    public RoomAccountResponse? StartingAccount { get; init; }
}

public record RoomAccountResponse(string Username, string Password);
