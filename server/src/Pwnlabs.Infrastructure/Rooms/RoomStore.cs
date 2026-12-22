using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Rooms.Teacher;

namespace Pwnlabs.Infrastructure.Rooms;

/// <summary>Reads the store from a folder or from a web server; see rooms/pack-store.ps1 for how it is made.</summary>
public class RoomStore(IOptions<RoomStoreOptions> options, IOptions<TeacherRoomOptions> limits, IHttpClientFactory http) : IRoomStore
{
    private string Index => options.Value.Index;
    private bool IsWeb => Index.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    public async Task<List<StoreRoom>> GetRoomsAsync(CancellationToken ct)
    {
        if (Index == "" || (!IsWeb && !File.Exists(Index))) return [];

        try
        {
            await using var stream = await OpenFileAsync(Index, ct);
            return await JsonSerializer.DeserializeAsync<List<StoreRoom>>(stream, JsonSerializerOptions.Web, ct) ?? [];
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            throw new ConflictException("The room store cannot be read right now.");
        }
    }

    public async Task<Stream> OpenAsync(StoreRoom room, CancellationToken ct)
    {
        // The list names a file next to it, never one somewhere else.
        if (room.File != Path.GetFileName(room.File)) throw new ConflictException("The store has an invalid file name for this room.");
        var address = IsWeb ? new Uri(new Uri(Index), room.File).ToString() : Path.Combine(Path.GetDirectoryName(Index)!, room.File);

        var content = new MemoryStream();
        await using (var source = await OpenFileAsync(address, ct))
        {
            await source.CopyToAsync(content, ct);
        }

        content.Position = 0;
        var hash = Convert.ToHexString(await SHA256.HashDataAsync(content, ct));
        if (!hash.Equals(room.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new ConflictException("The package does not match its checksum in the store, so it was not installed.");
        }

        content.Position = 0;
        return content;
    }

    private async Task<Stream> OpenFileAsync(string address, CancellationToken ct)
    {
        if (!IsWeb) return File.OpenRead(address);
        var client = http.CreateClient();
        client.MaxResponseContentBufferSize = limits.Value.MaxUploadMb * 1024L * 1024L;
        return new MemoryStream(await client.GetByteArrayAsync(address, ct));
    }
}
