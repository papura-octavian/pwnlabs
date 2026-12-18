using Pwnlabs.Application.Rooms.Catalog;

namespace Pwnlabs.Application.Abstractions;

public interface IRoomManifestSource
{
    Task<IReadOnlyList<RoomManifest>> LoadAsync(CancellationToken ct);
}
