namespace Pwnlabs.Application.Rooms.Catalog;

/// <summary>What one catalogue sync changed, so it can be logged at startup.</summary>
public record RoomCatalogSyncResult(int Added, int Updated, int Unpublished)
{
    public bool HasChanges => Added + Updated + Unpublished > 0;
}
