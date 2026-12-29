using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Rooms.Catalog;
using Pwnlabs.Application.Rooms.Dtos;
using Pwnlabs.Application.Rooms.Teacher;
using Pwnlabs.Application.Server;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Rooms.Store;

public enum StoreRoomState { Available, Installing, Installed, Update, Failed }

public record StoreResponse(DateTime? CheckedAt, bool Offline, List<StoreRoomResponse> Rooms);

/// <param name="RoomSlug">The room of this teacher, when it is installed and can be opened.</param>
/// <param name="Log">Why installing or updating it failed.</param>
/// <param name="Flags">Only when one room is asked for, and the same for the machines.</param>
public record StoreRoomResponse(string Slug, string Title, string Description, string Author, string Category, string? Topic, string Difficulty, int Points,
    int Players, bool NeedsKali, bool UsesAi, RoomResourcesResponse Resources, int Version, bool HasImage, string State, string? RoomSlug, DateTime? Added,
    string? Log = null, IReadOnlyList<StoreFlag>? Flags = null, IReadOnlyList<StoreMachine>? Machines = null, StoreRoomAi? Ai = null,
    bool IsMachine = false, bool NeedsRoot = false, bool HiddenFlags = false);

/// <param name="Model">The model the room was tested with.</param>
/// <param name="HasOllama">False when Ollama, the program that runs the models, does not answer on this server.</param>
/// <param name="IsHere">The server has the model already.</param>
/// <param name="SizeMb">Null when nobody knows it before the download.</param>
/// <param name="IsElsewhere">Another computer runs the models, so pwnlabs cannot download this one.</param>
public record StoreRoomAi(string Model, bool HasOllama, bool IsHere, long? SizeMb, bool IsElsewhere);

/// <param name="Error">Null when the room is installed or on its way.</param>
public record InstallResponse(string Slug, string? Error);

public interface IStoreService
{
    Task<StoreResponse> GetAsync(Guid teacherId, bool refresh, CancellationToken ct);
    Task<StoreRoomResponse> GetRoomAsync(Guid teacherId, string slug, CancellationToken ct);

    /// <summary>Installs rooms, or updates the ones with a newer version. Building goes on after the answer.</summary>
    Task<List<InstallResponse>> InstallAsync(Guid teacherId, IReadOnlyList<string> slugs, CancellationToken ct);
    Task RemoveAsync(Guid teacherId, string slug);
    Task<byte[]?> GetImageAsync(string slug, CancellationToken ct);

    /// <summary>A version was built and passed: the teachers who waited for it change to it.</summary>
    Task FinishAsync(Room room);

    /// <summary>Deletes the images of the rooms nobody needs. The rows stay, because old results point to them.</summary>
    Task CleanAsync();
}

/// <summary>
/// The store and what each teacher installed from it. The server keeps one copy of every version, so the second
/// teacher who installs a room gets it at once, and an update of one teacher changes nothing for the others.
/// </summary>
public class StoreService(
    IRoomStore store,
    IRoomRepository rooms,
    IRoomPackageReader packages,
    IRoomBuilder builder,
    IRoomJobQueue queue,
    ILabOrchestrator orchestrator,
    IServerCapacity capacity,
    IAiModels models,
    IOptions<LabOptions> labOptions) : IStoreService
{
    // Two teachers who press Install at the same moment must not make two copies, and a copy must not be
    // cleaned while somebody installs it.
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public async Task<StoreResponse> GetAsync(Guid teacherId, bool refresh, CancellationToken ct)
    {
        var list = await store.GetAsync(refresh, ct);
        var installed = await GetInstalledAsync(teacherId);
        return new StoreResponse(list.CheckedAt, list.Offline, list.Rooms.Select(r => ToResponse(r, installed.GetValueOrDefault(r.Slug))).ToList());
    }

    public async Task<StoreRoomResponse> GetRoomAsync(Guid teacherId, string slug, CancellationToken ct)
    {
        var entry = await FindAsync(slug, ct);
        return ToResponse(entry, (await GetInstalledAsync(teacherId)).GetValueOrDefault(slug)) with
        {
            Flags = entry.Flags ?? [],
            Machines = entry.Machines ?? [],
            Ai = entry.UsesAi ? await GetAiAsync(entry, ct) : null
        };
    }

    private async Task<StoreRoomAi> GetAiAsync(StoreEntry entry, CancellationToken ct)
    {
        var model = string.IsNullOrWhiteSpace(entry.AiModel) ? labOptions.Value.AiModel : entry.AiModel;
        var installed = await models.GetAsync(ct);
        var here = installed?.FirstOrDefault(m => m.Is(model));
        return new StoreRoomAi(model, installed is not null, here is not null,
            here?.SizeMb ?? labOptions.Value.AiModels.FirstOrDefault(m => m.Name == model)?.SizeMb, await models.AreElsewhereAsync());
    }

    public async Task<byte[]?> GetImageAsync(string slug, CancellationToken ct) => await store.GetImageAsync(await FindAsync(slug, ct), ct);

    public async Task<List<InstallResponse>> InstallAsync(Guid teacherId, IReadOnlyList<string> slugs, CancellationToken ct)
    {
        var result = new List<InstallResponse>();
        foreach (var slug in slugs.Distinct())
        {
            // One room that cannot be read does not stop the others.
            await Gate.WaitAsync(ct);
            try
            {
                await InstallOneAsync(teacherId, await FindAsync(slug, ct), ct);
                result.Add(new InstallResponse(slug, null));
            }
            catch (Exception ex) when (ex is ConflictException or NotFoundException)
            {
                result.Add(new InstallResponse(slug, ex.Message));
            }
            finally
            {
                Gate.Release();
            }
        }

        return result;
    }

    public async Task RemoveAsync(Guid teacherId, string slug)
    {
        var mine = (await GetInstalledAsync(teacherId)).GetValueOrDefault(slug) ?? throw new NotFoundException("This room is not installed.");
        CheckNotTesting(mine);
        rooms.Remove(mine);
        await rooms.SaveChangesAsync();
        await CleanAsync();
    }

    public async Task FinishAsync(Room room)
    {
        foreach (var waiting in await rooms.GetWaitingForAsync(room.Id)) await ChangeAsync(waiting, room);
        await CleanAsync();
    }

    public async Task CleanAsync()
    {
        await Gate.WaitAsync();
        try
        {
            foreach (var room in await rooms.GetUnusedAsync())
            {
                foreach (var image in RoomImages.Built(room)) await builder.RemoveImageAsync(image);
                room.Image = "";
                room.SolverImage = null;
                room.IsPublished = false;
            }

            await rooms.SaveChangesAsync();
        }
        finally
        {
            Gate.Release();
        }
    }

    private async Task InstallOneAsync(Guid teacherId, StoreEntry entry, CancellationToken ct)
    {
        var mine = (await GetInstalledAsync(teacherId)).GetValueOrDefault(entry.Slug);
        if (mine is { Room: { Image: not "" } current } && current.Version >= entry.Version) return;

        CheckNotTesting(mine);

        var versions = await rooms.GetVersionsAsync(entry.Slug);
        foreach (var version in versions.Where(v => v.Version >= entry.Version && v is { IsPublished: true, Image: not "" }))
        {
            // Somebody may have deleted the image in Docker, to make space.
            if (!await orchestrator.ImageExistsAsync(version.Image)) continue;

            if (mine is null) rooms.Add(new InstalledRoom { TeacherId = teacherId, RoomId = version.Id });
            else await ChangeAsync(mine, version);
            await rooms.SaveChangesAsync();
            return;
        }

        var room = versions.FirstOrDefault(v => v.StoreSlug is not null && v.Version == entry.Version);
        RoomPackage? package = null;
        if (room?.BuildStatus != RoomBuildStatus.Building)
        {
            await capacity.CheckDiskAsync();
            await using var zip = await store.OpenAsync(entry, ct);
            package = await packages.ReadAsync(zip, ct);
        }

        try
        {
            if (package is not null)
            {
                RoomImages.Check(package);
                if (package.Manifest.Slug != entry.Slug) throw new ConflictException("The package holds another room than the store says.");

                // The list decides which version this is, or a room whose package says less would ask for an update for ever.
                package = package with { Manifest = package.Manifest with { Version = entry.Version } };
                if (room is null)
                {
                    room = RoomManifests.CreateRoom(package.Manifest with
                    {
                        Slug = versions.Any(v => v.Slug == entry.Slug) ? $"{entry.Slug}-v{entry.Version}" : entry.Slug,
                        Image = ""
                    });
                    room.StoreSlug = entry.Slug;
                    rooms.Add(room);
                }

                room.BuildStatus = RoomBuildStatus.Building;
                room.BuildLog = "Waiting to be built.";
            }

            if (mine is null) rooms.Add(new InstalledRoom { TeacherId = teacherId, RoomId = room!.Id });
            else if (mine.RoomId != room!.Id) mine.NextRoomId = room.Id;
            await rooms.SaveChangesAsync();
        }
        catch
        {
            if (package is not null) packages.Delete(package);
            throw;
        }

        if (package is not null) queue.Add(new RoomJob(room.Id, package));
    }

    // The test uses the version it started with.
    private static void CheckNotTesting(InstalledRoom? mine)
    {
        if (mine?.AiTest == ModelTestStatus.Running) throw new ConflictException("Wait until the new AI model of this room is tested.");
    }

    private async Task ChangeAsync(InstalledRoom installed, Room room)
    {
        var old = installed.RoomId;
        // The teacher keeps the AI model they chose, but nobody tried it with this version.
        installed.AiModelPassed = null;
        installed.RoomId = room.Id;
        installed.NextRoomId = null;
        await rooms.SaveChangesAsync();
        await rooms.MoveStarAsync(installed.TeacherId, old, room.Id);
    }

    private async Task<StoreEntry> FindAsync(string slug, CancellationToken ct) =>
        (await store.GetAsync(refresh: false, ct)).Rooms.FirstOrDefault(r => r.Slug == slug)
            ?? throw new NotFoundException("The store does not have this room.");

    private async Task<Dictionary<string, InstalledRoom>> GetInstalledAsync(Guid teacherId) =>
        (await rooms.GetInstalledAsync(teacherId)).GroupBy(i => i.Room!.CatalogSlug)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(i => i.Room!.Version).First());

    private StoreRoomResponse ToResponse(StoreEntry entry, InstalledRoom? mine)
    {
        var state = StateOf(entry, mine);
        var limits = labOptions.Value;
        var machines = entry.Machines ?? [];
        var resources = new RoomResourcesResponse(entry.MemoryMb,
            limits.MemoryLimitMb + machines.Sum(m => limits.CompanionMemoryMb(m.MemoryMb)), limits.CpuLimit * (1 + machines.Count));

        return new StoreRoomResponse(entry.Slug, entry.Title, entry.Description, entry.Author, entry.Category, entry.Topic, entry.Difficulty, entry.Points,
            entry.Players, entry.NeedsKali, entry.UsesAi, resources, entry.Version, entry.Image is not null, state.ToString(),
            mine is { Room.Image: not "" } ? mine.Room.Slug : null, entry.Added,
            state == StoreRoomState.Failed ? (mine!.Next ?? mine.Room)!.BuildLog : null, IsMachine: entry.IsMachine, NeedsRoot: entry.NeedsRoot, HiddenFlags: entry.HiddenFlags);
    }

    private static StoreRoomState StateOf(StoreEntry entry, InstalledRoom? mine)
    {
        if (mine is null) return StoreRoomState.Available;
        var target = (mine.Next ?? mine.Room)!;
        if (target.BuildStatus == RoomBuildStatus.Building) return StoreRoomState.Installing;
        if (target.BuildStatus == RoomBuildStatus.Failed) return StoreRoomState.Failed;
        return mine.Room!.Version < entry.Version ? StoreRoomState.Update : StoreRoomState.Installed;
    }
}
