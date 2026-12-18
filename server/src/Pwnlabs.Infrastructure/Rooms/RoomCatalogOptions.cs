namespace Pwnlabs.Infrastructure.Rooms;

public class RoomCatalogOptions
{
    /// <summary>Folder that holds one sub-folder per room (rooms/&lt;slug&gt;/).</summary>
    public string ManifestsPath { get; set; } = string.Empty;

    /// <summary>Name of the manifest file inside each room folder.</summary>
    public string ManifestFileName { get; set; } = "room.json";

    /// <summary>Run the catalogue sync when the API starts.</summary>
    public bool SyncOnStartup { get; set; } = true;
}
