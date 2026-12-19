namespace Pwnlabs.Application.Labs.Dtos;

/// <summary>How far the current user is in one room. Kept across labs.</summary>
public record RoomProgressResponse
{
    // Keys of the flags already found, in the room's order.
    public List<string> FoundFlags { get; init; } = [];
    public int TotalFlags { get; init; }
    public bool Completed { get; init; }
}
