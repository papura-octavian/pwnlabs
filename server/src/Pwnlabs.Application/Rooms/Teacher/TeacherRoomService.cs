using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Rooms.Catalog;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Rooms.Teacher;

/// <param name="Usable">There is a version of the room that can be started.</param>
public record TeacherRoomResponse(string Slug, string Title, string Status, string Verification, bool HasSolver, bool Usable, string Log);

public record StoreRoomResponse(string Slug, string Title, string Description, string Category, string Difficulty, int Points, bool Installed,
    string? Topic, bool NeedsKali, bool UsesAi);

public interface ITeacherRoomService
{
    bool IsEnabled { get; }
    Task<List<TeacherRoomResponse>> GetAllAsync(Guid teacherId);
    Task<TeacherRoomResponse> UploadAsync(Guid teacherId, Stream zip, string? slug, CancellationToken ct);
    Task TestAgainAsync(Guid teacherId, string slug);
    Task DeleteAsync(Guid teacherId, string slug);
    Task<List<StoreRoomResponse>> GetStoreAsync(Guid teacherId, CancellationToken ct);
    Task<TeacherRoomResponse> InstallAsync(Guid teacherId, string storeSlug, CancellationToken ct);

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
    IRoomStore store,
    ILabRepository labs,
    IOptions<TeacherRoomOptions> options) : ITeacherRoomService
{
    private const int MaxLog = 20_000;

    public bool IsEnabled => options.Value.Enabled;

    public async Task<List<TeacherRoomResponse>> GetAllAsync(Guid teacherId) =>
        (await rooms.GetByOwnerAsync(teacherId)).Select(ToResponse).ToList();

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

        var package = await packages.ReadAsync(zip, ct);
        try
        {
            RoomCatalogSync.Validate(package.Manifest);
            if (package.Manifest.Players != 1) throw new ConflictException("Rooms for two players cannot be uploaded.");
            if (package.Manifest.Companions?.FirstOrDefault(c => !c.Image.StartsWith("pwnlabs/", StringComparison.Ordinal)) is { } foreign)
            {
                throw new ConflictException($"The companion '{foreign.Name}' uses '{foreign.Image}'. Companions can only use pwnlabs/ images.");
            }

            if (room is null)
            {
                // Two teachers may both have a room called "sql-basics".
                room = RoomCatalogSync.CreateRoom(package.Manifest with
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
        catch (Exception ex)
        {
            packages.Delete(package);
            if (ex is InvalidOperationException) throw new ConflictException(ex.Message);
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
        await RemoveImagesAsync(room.Image, room.SolverImage);
    }

    public async Task<List<StoreRoomResponse>> GetStoreAsync(Guid teacherId, CancellationToken ct)
    {
        var here = (await rooms.GetPublishedAsync(teacherId)).Select(r => r.StoreSlug ?? r.Slug)
            .Concat((await rooms.GetByOwnerAsync(teacherId)).Select(r => r.StoreSlug)).ToHashSet();

        return (await store.GetRoomsAsync(ct))
            .Select(r => new StoreRoomResponse(r.Slug, r.Title, r.Description, r.Category, r.Difficulty, r.Points, here.Contains(r.Slug),
                r.Topic, r.NeedsKali, r.UsesAi))
            .ToList();
    }

    public async Task<TeacherRoomResponse> InstallAsync(Guid teacherId, string storeSlug, CancellationToken ct)
    {
        var entry = (await store.GetRoomsAsync(ct)).FirstOrDefault(r => r.Slug == storeSlug)
            ?? throw new NotFoundException("The store does not have this room.");

        await using var package = await store.OpenAsync(entry, ct);
        return await UploadAsync(teacherId, package, slug: null, ct);
    }

    public async Task ProcessAsync(RoomJob job, CancellationToken ct)
    {
        var room = await rooms.GetByIdAsync(job.RoomId);
        var log = new StringBuilder();
        string? newImage = null, newSolver = null;
        var passed = false;

        try
        {
            if (room is null) return;

            var candidate = room;
            if (job.Package is { } package)
            {
                // Built under a new name: until everything passes, sessions keep using the old version.
                var version = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
                newImage = $"pwnlabs-teacher/{room.Slug}:{version}";
                await BuildAsync(package.ContextPath, newImage, "room", log, room, ct);

                if (package.SolverContextPath is not null)
                {
                    newSolver = $"pwnlabs-teacher/{room.Slug}-solver:{version}";
                    await BuildAsync(package.SolverContextPath, newSolver, "solve.py", log, room, ct);
                }

                candidate = RoomCatalogSync.CreateRoom(package.Manifest with { Slug = room.Slug, Image = newImage });
                candidate.OwnerId = room.OwnerId;
                candidate.SolverImage = newSolver;
            }

            await SaveLogAsync(room, log, "Testing the room...");
            (passed, var verification) = await verifier.VerifyAsync(candidate, log, ct);

            if (passed)
            {
                var (oldImage, oldSolver) = (room.Image, room.SolverImage);
                if (job.Package is not null)
                {
                    RoomCatalogSync.ApplyManifest(room, job.Package.Manifest with { Image = newImage!, IsPublished = true });
                    room.SolverImage = newSolver;
                    room.Verification = verification;
                }
                else if (verification == RoomVerification.Automatic)
                {
                    room.Verification = verification;
                }

                if (job.Package is not null) await RemoveImagesAsync(oldImage, oldSolver);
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
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            log.AppendLine($"The room could not be tested: {ex.Message}");
        }
        finally
        {
            if (job.Package is not null) packages.Delete(job.Package);
            if (!passed) await RemoveImagesAsync(newImage, newSolver);

            if (room is not null)
            {
                room.BuildStatus = passed ? RoomBuildStatus.Ready : RoomBuildStatus.Failed;
                await SaveLogAsync(room, log);
            }
        }
    }

    public async Task FailInterruptedAsync()
    {
        foreach (var room in await rooms.GetBuildingAsync())
        {
            room.BuildStatus = RoomBuildStatus.Failed;
            room.BuildLog = "The server was restarted before the room was ready. Upload it again.";
        }

        await rooms.SaveChangesAsync();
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

    private async Task RemoveImagesAsync(params string?[] images)
    {
        foreach (var image in images)
        {
            if (!string.IsNullOrEmpty(image)) await builder.RemoveImageAsync(image);
        }
    }

    private async Task<Room> FindAsync(Guid teacherId, string slug) =>
        (await rooms.GetByOwnerAsync(teacherId)).FirstOrDefault(r => r.Slug == slug) ?? throw new NotFoundException("Room not found.");

    private static TeacherRoomResponse ToResponse(Room room) => new(room.Slug, room.Title, room.BuildStatus.ToString(),
        room.Verification.ToString(), room.SolverImage is not null, room.Image != "", room.BuildLog ?? "");
}
