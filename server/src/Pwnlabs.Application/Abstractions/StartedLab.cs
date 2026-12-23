namespace Pwnlabs.Application.Abstractions;

public record StartedLab
{
    public string ContainerId { get; init; } = string.Empty;
    // Port on 127.0.0.1 where Docker published the lab. Students connect through ILabGateway.
    public int ContainerPort { get; init; }

    // Where the second player of a duel comes in; 0 for every other room.
    public int RivalPort { get; set; }
}