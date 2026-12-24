using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Rooms.Catalog;
using Pwnlabs.Application.Rooms.Dtos;
using Pwnlabs.Application.Rooms.Models;
using Pwnlabs.Application.Rooms.Store;
using Pwnlabs.Application.Server;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Rooms.Teacher;

/// <param name="Usable">There is a version of the room that can be started.</param>
/// <param name="StoreSlug">For a room from the store that is still on its way; null for a room the teacher made.</param>
/// <param name="Room">What the lists show, also before the room can be used.</param>
public record TeacherRoomResponse(string Slug, string Title, string Status, string Verification, bool HasSolver, bool Usable, string Log,
    string? StoreSlug, RoomResponse Room);

public interface ITeacherRoomService
{
    bool IsEnabled { get; }

    /// <summary>The rooms the teacher made, and the ones from the store that are being installed or failed.</summary>
    Task<List<TeacherRoomResponse>> GetAllAsync(Guid teacherId);
    Task<TeacherRoomResponse> UploadAsync(Guid teacherId, Stream zip, string? slug, CancellationToken ct);
    Task TestAgainAsync(Guid teacherId, string slug);
    Task DeleteAsync(Guid teacherId, string slug);

    /// <summary>Builds and tests one room. Called by the background worker.</summary>
    Task ProcessAsync(RoomJob job, CancellationToken ct);
    Task FailInterruptedAsync();
}

public class TeacherRoomService(
    IRoomRepository rooms,
    IRoomPackageReader packages,
    IRoomBuilder builder,
    IRoomVerifier verifier,
    IRoomJobQueue queue,
    IStoreService store,
    ILabRepository labs,
    IServerCapacity capacity,
    IRoomModels models,
    IOptions<TeacherRoomOptions> options) : ITeacherRoomService
{
    private const int MaxLog = 20_000;

    public bool IsEnabled => options.Value.Enabled;

    public async Task<List<TeacherRoomResponse>> GetAllAsync(Guid teacherId) =>
        (await rooms.GetByOwnerAsync(teacherId)).Select(ToResponse)
            .Concat((await rooms.GetInstalledAsync(teacherId))
                .Select(i => (Installed: i.Room!, Coming: i.Next ?? i.Room!))
                .Where(i => i.Coming.BuildStatus != RoomBuildStatus.Ready)
                .Select(i => ToResponse(i.Coming) with
                {
                    Slug = i.Installed.Slug, Usable = i.Installed.Image != "", StoreSlug = i.Installed.CatalogSlug
                }))
            .ToList();

    public async Task<TeacherRoomResponse> UploadAsync(Guid teacherId, Stream zip, string? slug, CancellationToken ct)
    {
        if (!IsEnabled) throw new ForbiddenException("This server does not accept rooms from teachers.");

        Room? room = null;
        if (slug is not null)
        {
            room = await FindAsync(teacherId, slug);
            if (room.BuildStatus == RoomBuildStatus.Building) throw new ConflictException("The room is still being built.");
        }
        else if ((await rooms.GetByOwnerAsync(teacherId)).Count >= options.Value.MaxRoomsPerTeacher)
        {
            throw new ConflictException($"You already have {options.Value.MaxRoomsPerTeacher} rooms. Delete one to add another.");
        }

        await capacity.CheckDiskAsync();
        var package = await packages.ReadAsync(zip, ct);
        try
        {
            RoomImages.Check(package);
            if (package.Manifest.Players != 1) throw new ConflictException("Rooms for two players cannot be uploaded.");

            if (room is null)
            {
                // Two teachers may both have a room called "sql-basics".
                room = RoomManifests.CreateRoom(package.Manifest with
                {
                    Slug = $"{package.Manifest.Slug}-{RandomNumberGenerator.GetString("abcdefghjkmnpqrstuvwxyz23456789", 6)}",
                    Image = ""
                });
                room.OwnerId = teacherId;
                room.StoreSlug = package.Manifest.Slug;
                rooms.Add(room);
            }

            room.BuildStatus = RoomBuildStatus.Building;
            room.BuildLog = "Waiting to be built.";
            await rooms.SaveChangesAsync();
        }
        catch
        {
            packages.Delete(package);
            throw;
        }

        queue.Add(new RoomJob(room.Id, package));
        return ToResponse(room);
    }

    public async Task TestAgainAsync(Guid teacherId, string slug)
    {
        var room = await FindAsync(teacherId, slug);
        if (room.BuildStatus == RoomBuildStatus.Building) throw new ConflictException("The room is still being built.");
        if (room.Image == "") throw new ConflictException("The room was never built. Upload it again.");

        room.BuildStatus = RoomBuildStatus.Building;
        room.BuildLog = "Waiting to be tested.";
        await rooms.SaveChangesAsync();
        queue.Add(new RoomJob(room.Id, null));
    }

    public async Task DeleteAsync(Guid teacherId, string slug)
    {
        var room = await FindAsync(teacherId, slug);
        if (room.BuildStatus == RoomBuildStatus.Building) throw new ConflictException("Wait until the room is built.");
        if (await labs.AnyRunningInRoomAsync(room.Id)) throw new ConflictException("The room has running labs. Stop them first.");

        await labs.DeleteStoppedInRoomAsync(room.Id);
        rooms.Remove(room);
        await rooms.SaveChangesAsync();
        await RemoveImagesAsync(RoomImages.Built(room));
    }

    public async Task ProcessAsync(RoomJob job, CancellationToken ct)
    {
        var room = await rooms.GetByIdAsync(job.RoomId);
        var log = new StringBuilder();
        var built = new List<string>();
        var passed = false;

        try
        {
            if (room is null) return;

            var candidate = room;
            RoomManifest? manifest = null;
            if (job.Package is { } package)
            {
                // Built under a new name: until everything passes, sessions keep using the old version.
                var version = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
                async Task<string> BuildPartAsync(string context, string part, string what)
                {
                    var image = RoomImages.NameOf(room, version, part);
                    await BuildAsync(context, image, what, log, room, ct);
                    built.Add(image);
                    return image;
                }

                var others = new Dictionary<string, string>();
                foreach (var (name, context) in package.Companions)
                {
                    others[$"pwnlabs/{name}:latest"] = await BuildPartAsync(context, name, name);
                }

                manifest = package.Manifest with
                {
                    Slug = room.Slug,
                    Image = await BuildPartAsync(package.ContextPath, "", "room"),
                    IsPublished = true,
                    Companions = package.Manifest.Companions?.Select(c => c with { Image = others.GetValueOrDefault(c.Image, c.Image) }).ToList()
                };

                candidate = RoomManifests.CreateRoom(manifest);
                candidate.OwnerId = room.OwnerId;
                if (package.SolverContextPath is not null && (candidate.UsesAi || RoomVerifier.UsesSolver(candidate)))
                {
                    candidate.SolverImage = await BuildPartAsync(package.SolverContextPath, "solver", "solve.py");
                }
            }

            if (candidate.UsesAi) log.AppendLine(await models.BringAsync(candidate, text => SaveLogAsync(room, log, text), ct));

            await SaveLogAsync(room, log, "Testing the room...");
            (passed, var verification) = await verifier.VerifyAsync(candidate, log, ct);

            if (passed)
            {
                if (manifest is not null)
                {
                    var old = RoomImages.Built(room);
                    RoomManifests.Apply(room, manifest);
                    room.SolverImage = candidate.SolverImage;
                    room.Verification = verification;
                    await RemoveImagesAsync(old);
                }
                else if (verification == RoomVerification.Automatic)
                {
                    room.Verification = verification;
                }
            }
            else if (job.Package is null)
            {
                // It worked before and does not any more.
                room.Verification = RoomVerification.NotTested;
            }
        }
        catch (RoomBuildException ex)
        {
            log.AppendLine(ex.Output).AppendLine(ex.Message);
        }
        catch (ConflictException ex)
        {
            log.AppendLine(ex.Message);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            log.AppendLine($"The room could not be tested: {ex.Message}");
        }
        finally
        {
            if (job.Package is not null) packages.Delete(job.Package);
            if (!passed) await RemoveImagesAsync(built);

            if (room is not null)
            {
                room.BuildStatus = passed ? RoomBuildStatus.Ready : RoomBuildStatus.Failed;
                await SaveLogAsync(room, log);
                if (passed && room.OwnerId is null) await store.FinishAsync(room);
            }
        }
    }

    public async Task FailInterruptedAsync()
    {
        foreach (var room in await rooms.GetBuildingAsync())
        {
            room.BuildStatus = RoomBuildStatus.Failed;
            room.BuildLog = $"The server was restarted before the room was ready. {(room.OwnerId is null ? "Install" : "Upload")} it again.";
        }

        await rooms.SaveChangesAsync();
        await store.CleanAsync();
    }

    private async Task BuildAsync(string context, string image, string what, StringBuilder log, Room room, CancellationToken ct)
    {
        await SaveLogAsync(room, log, $"Building the {what}...");
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromMinutes(options.Value.BuildTimeoutMinutes));
        try
        {
            await builder.BuildAsync(context, image, limit.Token);
            log.AppendLine($"Built the {what}.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new RoomBuildException($"The build took longer than {options.Value.BuildTimeoutMinutes} minutes.", "");
        }
    }

    // The end of the log is the part that explains a failure.
    private Task SaveLogAsync(Room room, StringBuilder log, string? now = null)
    {
        var text = (log.ToString() + now).Replace("\0", "").TrimEnd();
        room.BuildLog = text.Length > MaxLog ? "...\n" + text[^MaxLog..] : text;
        return rooms.SaveChangesAsync();
    }

    private async Task RemoveImagesAsync(List<string> images)
    {
        foreach (var image in images) await builder.RemoveImageAsync(image);
    }

    private async Task<Room> FindAsync(Guid teacherId, string slug) =>
        (await rooms.GetByOwnerAsync(teacherId)).FirstOrDefault(r => r.Slug == slug) ?? throw new NotFoundException("Room not found.");

    private static TeacherRoomResponse ToResponse(Room room) => new(room.Slug, room.Title, room.BuildStatus.ToString(),
        room.Verification.ToString(), room.SolverImage is not null, room.Image != "", room.BuildLog ?? "", null, RoomService.ToResponse(room));
}
