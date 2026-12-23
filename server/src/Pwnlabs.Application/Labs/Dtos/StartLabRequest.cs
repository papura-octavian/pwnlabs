using System.ComponentModel.DataAnnotations;

namespace Pwnlabs.Application.Labs.Dtos;

public record StartLabRequest
{
    [Required]
    public string RoomSlug { get; init; } = string.Empty;

    // Required for students: they work only inside a session.
    public Guid? SessionId { get; init; }
}