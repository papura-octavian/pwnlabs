using System.Formats.Tar;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Rooms.Catalog;
using Pwnlabs.Application.Rooms.Teacher;

namespace Pwnlabs.Infrastructure.Rooms;

/// <summary>
/// Turns an uploaded zip into Docker build contexts. The files go straight into tar files and are
/// never written to disk under their own names, so a name such as ../../x cannot leave the folder.
/// </summary>
public partial class ZipRoomPackageReader(IOptions<TeacherRoomOptions> options) : IRoomPackageReader
{
    private const int MaxFiles = 2000;
    private const string Solver = "solve.py";
    private const string Companions = "companions/";
    private static readonly JsonSerializerOptions ManifestOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        // A missing field or an explicit null fails instead of silently becoming null/0.
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    private static readonly string WorkFolder = Path.Combine(Path.GetTempPath(), "pwnlabs-rooms");

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex SlugPattern();

    public async Task<RoomPackage> ReadAsync(Stream zip, CancellationToken ct)
    {
        Dictionary<string, byte[]> files;
        try
        {
            files = await UnpackAsync(zip, ct);
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentOutOfRangeException)
        {
            // ArgumentOutOfRange: the file is shorter than the smallest zip.
            throw new ConflictException("The file is not a valid zip archive.");
        }

        if (!files.TryGetValue("room.json", out var manifestFile)) throw new ConflictException("The zip has no room.json.");
        if (!files.ContainsKey("Dockerfile")) throw new ConflictException("The zip has no Dockerfile.");
        var manifest = ParseManifest(manifestFile);

        Directory.CreateDirectory(WorkFolder);
        var name = Path.Combine(WorkFolder, Guid.NewGuid().ToString("N"));

        // The solution must not end up inside the room that students attack.
        await WriteTarAsync(name + ".tar", files.Where(f => f.Key != Solver && !f.Key.EndsWith(".md") && !f.Key.StartsWith(Companions)), ct);

        // The other machines of the room, each with a Dockerfile of its own.
        var companions = new Dictionary<string, string>();
        foreach (var folder in files.Keys.Where(f => f.StartsWith(Companions) && f.EndsWith("/Dockerfile")).Select(f => f.Split('/')[1]).Distinct())
        {
            if (!SlugPattern().IsMatch(folder)) continue;
            var inside = $"{Companions}{folder}/";
            companions[folder] = $"{name}-{folder}.tar";
            await WriteTarAsync(companions[folder], files.Where(f => f.Key.StartsWith(inside)).Select(f => KeyValuePair.Create(f.Key[inside.Length..], f.Value)), ct);
        }

        string? solverContext = null;
        if (files.ContainsKey(Solver))
        {
            solverContext = name + "-solver.tar";
            var dockerfile = Encoding.UTF8.GetBytes($"FROM {options.Value.SolverBaseImage}\nCOPY . /solve\n");
            var solverFiles = files.Where(f => f.Key is not ("Dockerfile" or ".dockerignore") && !f.Key.StartsWith(Companions)).Append(new("Dockerfile", dockerfile));
            await WriteTarAsync(solverContext, solverFiles, ct);
        }

        return new RoomPackage(manifest, name + ".tar", solverContext, companions);
    }

    public void Delete(RoomPackage package)
    {
        File.Delete(package.ContextPath);
        if (package.SolverContextPath is not null) File.Delete(package.SolverContextPath);
        foreach (var companion in package.Companions.Values) File.Delete(companion);
    }

    public async Task<byte[]> GetTemplateAsync(CancellationToken ct)
    {
        var folder = options.Value.TemplatePath;
        using var result = new MemoryStream();
        using (var archive = new ZipArchive(result, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            {
                var entry = archive.CreateEntry("my-room/" + Path.GetRelativePath(folder, file).Replace('\\', '/'));
                await using var target = entry.Open();
                await using var source = File.OpenRead(file);
                await source.CopyToAsync(target, ct);
            }
        }

        return result.ToArray();
    }

    private async Task<Dictionary<string, byte[]>> UnpackAsync(Stream zip, CancellationToken ct)
    {
        using (var archive = new ZipArchive(zip, ZipArchiveMode.Read))
        {
            var entries = archive.Entries
                .Select(e => (Entry: e, Name: e.FullName.Replace('\\', '/')))
                .Where(e => !e.Name.EndsWith('/') && !e.Name.StartsWith("__MACOSX/") && !e.Name.Contains("/.git/") && !e.Name.StartsWith(".git/"))
                .ToList();

            if (entries.Count > MaxFiles) throw new ConflictException($"The zip has more than {MaxFiles} files.");
            if (entries.FirstOrDefault(e => e.Name.StartsWith('/') || e.Name.Split('/').Contains("..") || e.Name.Contains(':')).Name is { } bad)
            {
                throw new ConflictException($"The zip has a file with an invalid name: {bad}");
            }

            // Zipping a folder puts everything one level down.
            var folders = entries.Select(e => e.Name.Contains('/') ? e.Name[..(e.Name.IndexOf('/') + 1)] : "").Distinct().ToList();
            var prefix = folders.Count == 1 ? folders[0] : "";

            var files = new Dictionary<string, byte[]>();
            var left = options.Value.MaxUnpackedMb * 1024L * 1024L;
            var buffer = new byte[81920];

            foreach (var (entry, name) in entries)
            {
                // The size is counted while reading: the one written in the zip may be a lie.
                using var content = new MemoryStream();
                await using var source = entry.Open();
                int read;
                while ((read = await source.ReadAsync(buffer, ct)) > 0)
                {
                    left -= read;
                    if (left < 0) throw new ConflictException($"The room is larger than {options.Value.MaxUnpackedMb} MB when unpacked.");
                    content.Write(buffer, 0, read);
                }

                files[name[prefix.Length..]] = content.ToArray();
            }

            return files;
        }
    }

    private static RoomManifest ParseManifest(byte[] file)
    {
        try
        {
            // The platform chooses the image name and publishes the room, so a teacher does not write them.
            var json = JsonNode.Parse(file.AsSpan().TrimStart("\uFEFF"u8), documentOptions: new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })!.AsObject();
            json["image"] = "built-by-pwnlabs";
            json["isPublished"] = true;
            var manifest = json.Deserialize<RoomManifest>(ManifestOptions)!;

            if (manifest.Slug.Length > 40 || !SlugPattern().IsMatch(manifest.Slug))
            {
                throw new ConflictException("The slug in room.json can have at most 40 lower-case letters, digits and dashes, for example sql-basics.");
            }

            return manifest;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            throw new ConflictException($"room.json is not valid: {ex.Message}");
        }
    }

    private static async Task WriteTarAsync(string path, IEnumerable<KeyValuePair<string, byte[]>> files, CancellationToken ct)
    {
        await using var tar = new TarWriter(File.Create(path));
        foreach (var (name, content) in files)
        {
            // Scripts saved on Windows do not start in Linux.
            var data = name.EndsWith(".sh") || name.EndsWith(".py")
                ? Encoding.Latin1.GetBytes(Encoding.Latin1.GetString(content).Replace("\r\n", "\n"))
                : content;

            await tar.WriteEntryAsync(new PaxTarEntry(TarEntryType.RegularFile, name)
            {
                DataStream = new MemoryStream(data),
                Mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead
                    | (name.EndsWith(".sh") ? UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute : 0)
            }, ct);
        }
    }
}
