using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Rooms.Store;
using Pwnlabs.Application.Rooms.Teacher;

namespace Pwnlabs.Infrastructure.Rooms;

/// <summary>
/// Reads the store from a folder or from a web address; tools/pack.py of the pwnlabs-rooms repository makes it. What comes
/// from the web is kept on the disk, so the list and its pictures still show when the address does not answer.
/// </summary>
public partial class RoomStore(IOptions<RoomStoreOptions> options, IOptions<TeacherRoomOptions> limits, IHttpClientFactory http,
    ILogger<RoomStore> logger) : IRoomStore
{
    private const int MaxListBytes = 20 * 1024 * 1024, MaxImageBytes = 2 * 1024 * 1024;
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    // The list names files next to it, never one somewhere else.
    [GeneratedRegex("^[a-z0-9]+([.-][a-z0-9]+)*$")]
    private static partial Regex FileNamePattern();

    private readonly SemaphoreSlim _reading = new(1, 1);
    private StoreList? _list;
    private DateTime _nextTry;

    private string Index => options.Value.Index;
    private bool IsWeb => Index.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    // A folder for each address, so changing the address never shows the rooms of the old one.
    private string Kept => Path.Combine(Path.GetTempPath(), "pwnlabs-store",
        Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Index)))[..16]);

    public async Task<StoreList> GetAsync(bool refresh, CancellationToken ct)
    {
        if (!refresh && _list is not null && DateTime.UtcNow < _nextTry) return _list;

        await _reading.WaitAsync(ct);
        try
        {
            // Somebody else read it while this request waited.
            if (!refresh && _list is not null && DateTime.UtcNow < _nextTry) return _list;
            _list = IsWeb ? await ReadWebAsync(ct) : await ReadFolderAsync(ct);
            _nextTry = DateTime.UtcNow + (IsWeb ? _list.Offline ? TimeSpan.FromMinutes(1) : TimeSpan.FromMinutes(options.Value.RefreshMinutes) : TimeSpan.Zero);
            return _list;
        }
        finally
        {
            _reading.Release();
        }
    }

    public async Task<Stream> OpenAsync(StoreEntry room, CancellationToken ct)
    {
        byte[] content;
        try
        {
            content = await ReadNextToListAsync(room.File, limits.Value.MaxUploadMb * 1024 * 1024, ct);
        }
        catch (Exception ex) when (IsUnreachable(ex, ct))
        {
            throw new ConflictException("The store does not answer, so the room could not be downloaded.");
        }

        if (!Convert.ToHexString(SHA256.HashData(content)).Equals(room.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new ConflictException("The package does not match its checksum in the store, so it was not installed.");
        }

        return new MemoryStream(content);
    }

    public async Task<byte[]?> GetImageAsync(StoreEntry room, CancellationToken ct)
    {
        if (room.Image is null) return null;
        var kept = Path.Combine(Kept, $"{room.Slug}-{room.Version}.webp");
        try
        {
            if (IsWeb && File.Exists(kept)) return await File.ReadAllBytesAsync(kept, ct);
            var image = await ReadNextToListAsync(room.Image, MaxImageBytes, ct);
            if (IsWeb) await KeepAsync(kept, image, ct);
            return image;
        }
        catch (Exception ex) when (ex is ConflictException || IsUnreachable(ex, ct))
        {
            return null;
        }
    }

    private async Task<StoreList> ReadFolderAsync(CancellationToken ct)
    {
        if (Index == "" || !File.Exists(Index)) return new StoreList([], null, false);
        return new StoreList(Parse(await File.ReadAllBytesAsync(Index, ct)), DateTime.UtcNow, false);
    }

    private async Task<StoreList> ReadWebAsync(CancellationToken ct)
    {
        var kept = Path.Combine(Kept, "index.json");
        try
        {
            var content = await DownloadAsync(new Uri(Index), MaxListBytes, ct);
            var list = new StoreList(Parse(content), DateTime.UtcNow, false);
            await KeepAsync(kept, content, ct);
            return list;
        }
        catch (Exception ex) when (ex is ConflictException || IsUnreachable(ex, ct))
        {
            logger.LogWarning("The room store at {Index} cannot be read: {Reason}", Index, ex.Message);
            if (_list is { CheckedAt: not null }) return _list with { Offline = true };
            return File.Exists(kept)
                ? new StoreList(Parse(await File.ReadAllBytesAsync(kept, ct)), File.GetLastWriteTimeUtc(kept), true)
                : new StoreList([], null, true);
        }
    }

    // One bad line must not hide the others.
    private List<StoreEntry> Parse(byte[] content)
    {
        try
        {
            var entries = JsonSerializer.Deserialize<List<StoreEntry>>(content.AsSpan().TrimStart("\uFEFF"u8), JsonSerializerOptions.Web) ?? [];
            return entries.Where(e => e is { Slug: not null, Title: not null, Description: not null, Category: not null, Difficulty: not null, File: not null, Sha256: not null }
                && FileNamePattern().IsMatch(e.Slug)).DistinctBy(e => e.Slug).ToList();
        }
        catch (JsonException ex)
        {
            throw new ConflictException($"The list of the room store is not valid: {ex.Message}");
        }
    }

    private async Task<byte[]> ReadNextToListAsync(string file, int maxBytes, CancellationToken ct)
    {
        if (!FileNamePattern().IsMatch(file)) throw new ConflictException("The store has an invalid file name for this room.");
        return IsWeb
            ? await DownloadAsync(new Uri(new Uri(Index), file), maxBytes, ct)
            : await File.ReadAllBytesAsync(Path.Combine(Path.GetDirectoryName(Index)!, file), ct);
    }

    private async Task<byte[]> DownloadAsync(Uri address, int maxBytes, CancellationToken ct)
    {
        using var client = http.CreateClient();
        client.MaxResponseContentBufferSize = maxBytes;
        client.Timeout = maxBytes > MaxListBytes ? TimeSpan.FromMinutes(2) : Patience;
        return await client.GetByteArrayAsync(address, ct);
    }

    private async Task KeepAsync(string path, byte[] content, CancellationToken ct)
    {
        try
        {
            Directory.CreateDirectory(Kept);
            await File.WriteAllBytesAsync(path, content, ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("The room store could not be kept for later: {Reason}", ex.Message);
        }
    }

    // A timeout looks like a cancelled task, but the caller did not cancel it.
    private static bool IsUnreachable(Exception ex, CancellationToken ct) =>
        ex is HttpRequestException or IOException || (ex is TaskCanceledException && !ct.IsCancellationRequested);
}
