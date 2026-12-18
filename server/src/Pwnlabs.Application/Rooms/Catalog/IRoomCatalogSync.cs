namespace Pwnlabs.Application.Rooms.Catalog;

public interface IRoomCatalogSync
{
    /// <summary>
    /// Makes the Rooms table match the room manifests: adds new rooms, updates changed ones
    /// and unpublishes published rooms that no longer have a manifest.
    /// </summary>
    Task<RoomCatalogSyncResult> SyncAsync(CancellationToken ct);
}
