namespace Pwnlabs.Application.Labs.Dtos;

public record LabResponse
{
    public Guid Id { get; init; }
    public string Url { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string RoomSlug { get; init; } = string.Empty;
    public string RoomTitle { get; init; } = string.Empty;
    public Guid? SessionId { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime ExpiresAt { get; init; }
}