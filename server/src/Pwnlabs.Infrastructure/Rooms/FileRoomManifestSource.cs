using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Rooms.Catalog;

namespace Pwnlabs.Infrastructure.Rooms;

/// <summary>
/// Reads rooms/&lt;slug&gt;/room.json for every room folder. A folder without a manifest is skipped,
/// so a room that is still being built does not show up yet.
/// </summary>
public class FileRoomManifestSource : IRoomManifestSource
{
    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        // A missing field or an explicit null fails instead of silently becoming null/0.
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    private readonly RoomCatalogOptions _options;

    public FileRoomManifestSource(IOptions<RoomCatalogOptions> options)
    {
        _options = options.Value;
    }

    public async Task<IReadOnlyList<RoomManifest>> LoadAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_options.ManifestsPath))
        {
            throw new InvalidOperationException("RoomCatalog:ManifestsPath is not configured.");
        }

        if (!Directory.Exists(_options.ManifestsPath))
        {
            throw new DirectoryNotFoundException(
                $"Room manifests folder '{_options.ManifestsPath}' does not exist.");
        }

        var manifests = new List<RoomManifest>();

        var roomFolders = Directory.GetDirectories(_options.ManifestsPath).OrderBy(d => d, StringComparer.Ordinal);

        foreach (var folder in roomFolders)
        {
            var file = Path.Combine(folder, _options.ManifestFileName);

            if (!File.Exists(file))
            {
                continue;
            }

            manifests.Add(await ReadAsync(file, ct));
        }

        return manifests;
    }

    private static async Task<RoomManifest> ReadAsync(string file, CancellationToken ct)
    {
        try
        {
            await using var stream = File.OpenRead(file);

            return await JsonSerializer.DeserializeAsync<RoomManifest>(stream, JsonOptions, ct)
                ?? throw new InvalidOperationException($"Room manifest '{file}' is empty.");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"Room manifest '{file}' is not valid: {ex.Message}", ex);
        }
    }
}
