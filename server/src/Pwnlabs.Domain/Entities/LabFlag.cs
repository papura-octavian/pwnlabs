namespace Pwnlabs.Domain.Entities;

/// <summary>The value one lab got for one room flag. Only its SHA-256 hash is stored.</summary>
public class LabFlag
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required Guid LabInstanceId { get; set; }
    public LabInstance? LabInstance { get; set; }
    public required Guid RoomFlagId { get; set; }
    public RoomFlag? RoomFlag { get; set; }
    public required string FlagHash { get; set; }
}
