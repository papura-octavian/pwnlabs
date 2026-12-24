using Pwnlabs.Application.Rooms.Catalog;

namespace Pwnlabs.Application.Rooms.Teacher;

/// <summary>A room folder a teacher uploaded, checked and ready to build.</summary>
/// <param name="ContextPath">Tar file with the Docker build context, without solve.py.</param>
/// <param name="SolverContextPath">The same for the image of solve.py; null when the room has none.</param>
/// <param name="Companions">The same for the other machines the package brings, by the name of their folder in companions/.
/// A companion with the image pwnlabs/&lt;name&gt; then uses the one built from there.</param>
public record RoomPackage(RoomManifest Manifest, string ContextPath, string? SolverContextPath, IReadOnlyDictionary<string, string> Companions);

public interface IRoomPackageReader
{
    /// <summary>Checks the zip and unpacks it to tar files. Throws ConflictException with the reason when it is not valid.</summary>
    Task<RoomPackage> ReadAsync(Stream zip, CancellationToken ct);
    void Delete(RoomPackage package);

    /// <summary>The example room, as a zip.</summary>
    Task<byte[]> GetTemplateAsync(CancellationToken ct);
}

public interface IRoomBuilder
{
    /// <summary>Builds an image and returns the output. Throws RoomBuildException when the build fails.</summary>
    Task<string> BuildAsync(string contextPath, string image, CancellationToken ct);
    Task RemoveImageAsync(string image);
}

public class RoomBuildException(string message, string output) : Exception(message)
{
    public string Output => output;
}

/// <summary>Asks a running copy of a room for its first page.</summary>
public interface IRoomProbe
{
    Task<bool> AnswersAsync(int port, TimeSpan timeout, CancellationToken ct);
}

public record StoreRoom(string Slug, string Title, string Description, string Category, string Difficulty, int Points,
    string File, string Sha256, string? Topic = null, bool NeedsKali = false, bool UsesAi = false);

public interface IRoomStore
{
    Task<List<StoreRoom>> GetRoomsAsync(CancellationToken ct);

    /// <summary>The package of a room, after its checksum was compared with the list.</summary>
    Task<Stream> OpenAsync(StoreRoom room, CancellationToken ct);
}

/// <summary>One room to build and test, or only to test again when there is no package.</summary>
public record RoomJob(Guid RoomId, RoomPackage? Package);

public interface IRoomJobQueue
{
    void Add(RoomJob job);
    IAsyncEnumerable<RoomJob> ReadAllAsync(CancellationToken ct);
}
