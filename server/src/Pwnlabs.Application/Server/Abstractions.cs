namespace Pwnlabs.Application.Server;

/// <param name="MemoryMb">Of all the cards together: a model can be split between them.</param>
public record GraphicsCard(string Name, long MemoryMb);

/// <param name="MemoryMb">All the memory (RAM) of the computer pwnlabs runs on, also what Docker does not get.</param>
public record ServerHardware(long MemoryMb, GraphicsCard? Card);

/// <summary>What pwnlabs finds out about the computer by itself.</summary>
public interface IServerHardware
{
    Task<ServerHardware> GetAsync();

    /// <summary>Free space on the disk where Docker keeps the images; null when it cannot be found out.</summary>
    long? GetFreeDiskMb(string dockerFolder);
}

public record InstalledModel(string Name, long SizeMb);

/// <summary>The models of the Ollama that runs next to pwnlabs.</summary>
public interface IAiModels
{
    /// <summary>Null when this installation has no Ollama, or it does not answer.</summary>
    Task<List<InstalledModel>?> GetAsync(CancellationToken ct);
    Task RemoveAsync(string name, CancellationToken ct);
}
