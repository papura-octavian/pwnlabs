using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Domain.Entities;

/// <summary>A room of the store that a teacher installed. The server keeps one copy of the room for everybody;
/// this row says who sees it.</summary>
public class InstalledRoom
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required Guid TeacherId { get; set; }
    public required Guid RoomId { get; set; }
    public Room? Room { get; set; }

    // The newer version that is being built. Until it passes, the teacher works with RoomId.
    public Guid? NextRoomId { get; set; }
    public Room? Next { get; set; }

    // The AI model this teacher chose for the room; null for the one the room was tested with.
    public string? AiModel { get; set; }

    // It answers through the API key of the teacher, not on the server.
    public bool AiWithKey { get; set; }

    // Whether pwnlabs solved this version of the room with that model; null when it did not try.
    public bool? AiModelPassed { get; set; }

    // A model that is being tried, or that failed and waits for the teacher to decide. Labs do not use it yet.
    public string? NextAiModel { get; set; }
    public bool NextAiWithKey { get; set; }
    public ModelTestStatus AiTest { get; set; }
    public string? AiTestText { get; set; }
    public string? AiTestLog { get; set; }

    public DateTime InstalledAt { get; set; } = DateTime.UtcNow;
}
