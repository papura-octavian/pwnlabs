namespace Pwnlabs.Application.Rooms.Store;

/// <summary>One room in the list of the store (index.json, made by tools/pack.py of pwnlabs-rooms).</summary>
/// <param name="File">The package, next to the list.</param>
/// <param name="Image">A picture of the first page, next to the list; null when the room has none.</param>
/// <param name="IsMachine">It has several open ports, so students need the Kali of pwnlabs.</param>
/// <param name="NeedsRoot">One of its machines has root inside itself.</param>
/// <param name="HiddenFlags">Students see only how many flags there are.</param>
/// <param name="Added">When the room came into the store; null in a list that does not say.</param>
public record StoreEntry(string Slug, string Title, string Description, string Category, string Difficulty, int Points,
    string File, string Sha256, int Version = 1, string? Topic = null, bool NeedsKali = false, bool UsesAi = false,
    int Players = 1, int? MemoryMb = null, string? Image = null, string Author = "pwnlabs",
    IReadOnlyList<StoreFlag>? Flags = null, IReadOnlyList<StoreMachine>? Machines = null, string? AiModel = null,
    DateTime? Added = null, bool IsMachine = false, bool NeedsRoot = false, bool HiddenFlags = false);

public record StoreFlag(string Title, string Hint);

/// <summary>A machine of the room next to its main one.</summary>
/// <param name="Behind">The machine that reaches it; null when that is the main one.</param>
public record StoreMachine(string Name, string? Behind = null, int? MemoryMb = null);

/// <param name="CheckedAt">When the list was read from its source; null when that never worked.</param>
/// <param name="Offline">The source does not answer, so this is the last list that was read.</param>
public record StoreList(IReadOnlyList<StoreEntry> Rooms, DateTime? CheckedAt, bool Offline);

public interface IRoomStore
{
    /// <summary>The list, read again from its source when it is old or when that is asked.</summary>
    Task<StoreList> GetAsync(bool refresh, CancellationToken ct);

    /// <summary>The package of a room, after its checksum was compared with the list.</summary>
    Task<Stream> OpenAsync(StoreEntry room, CancellationToken ct);

    /// <summary>The picture of a room (webp), or null when there is none.</summary>
    Task<byte[]?> GetImageAsync(StoreEntry room, CancellationToken ct);
}
