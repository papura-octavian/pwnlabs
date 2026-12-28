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

/// <param name="CanChat">False for a model that only makes embeddings, which no room can talk to.</param>
public record InstalledModel(string Name, long SizeMb, bool CanChat = true)
{
    // A model takes its own size in the graphics memory, and some more for the conversation it reads.
    private const double ConversationShare = 1.15;

    public static long NeededMb(long sizeMb) => (long)Math.Round(sizeMb * ConversationShare);

    // For Ollama, "name" and "name:latest" are the same model.
    public bool Is(string name) => Name == name || Name == name + ":latest";
}

/// <summary>The models of the Ollama that runs next to pwnlabs, or of the computer the owner chose instead.</summary>
public interface IAiModels
{
    /// <summary>Null when this installation has no Ollama, or it does not answer.</summary>
    Task<List<InstalledModel>?> GetAsync(CancellationToken ct);
    Task RemoveAsync(string name, CancellationToken ct);

    /// <summary>Another computer runs them. pwnlabs only asks it, and neither downloads nor removes anything there.</summary>
    Task<bool> AreElsewhereAsync();

    /// <summary>Downloads a model. Started again after a failure, Ollama goes on from where it stopped.</summary>
    /// <param name="report">Gets the megabytes that are here and all of them, many times a second.</param>
    Task PullAsync(string name, Func<long, long, Task> report, CancellationToken ct);
}
