using Pwnlabs.Application.Abstractions;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Rooms.Catalog;

public class RoomCatalogSync : IRoomCatalogSync
{
    private readonly IRoomManifestSource _manifestSource;
    private readonly IRoomRepository _roomRepository;

    public RoomCatalogSync(IRoomManifestSource manifestSource, IRoomRepository roomRepository)
    {
        _manifestSource = manifestSource;
        _roomRepository = roomRepository;
    }

    public async Task<RoomCatalogSyncResult> SyncAsync(CancellationToken ct)
    {
        var manifests = await _manifestSource.LoadAsync(ct);

        // No manifests at all is almost always a wrong path in configuration.
        // Unpublishing every room because of that would hide the whole catalogue.
        if (manifests.Count == 0)
        {
            return new RoomCatalogSyncResult(0, 0, 0);
        }

        foreach (var manifest in manifests)
        {
            Validate(manifest);
        }

        var duplicate = manifests
            .GroupBy(m => m.Slug)
            .FirstOrDefault(g => g.Count() > 1);

        if (duplicate is not null)
        {
            throw new InvalidOperationException(
                $"Room slug '{duplicate.Key}' is used by more than one room manifest.");
        }

        var roomsBySlug = (await _roomRepository.GetAllAsync())
            .ToDictionary(r => r.Slug);

        int added = 0, updated = 0, unpublished = 0;

        foreach (var manifest in manifests)
        {
            if (roomsBySlug.TryGetValue(manifest.Slug, out var room))
            {
                if (ApplyManifest(room, manifest))
                {
                    updated++;
                }
            }
            else
            {
                _roomRepository.Add(CreateRoom(manifest));
                added++;
            }
        }

        // A room is never deleted: old labs and solves still point to it.
        // Without a manifest it simply leaves the catalogue.
        var manifestSlugs = manifests.Select(m => m.Slug).ToHashSet();

        foreach (var room in roomsBySlug.Values)
        {
            if (room.IsPublished && !manifestSlugs.Contains(room.Slug))
            {
                room.IsPublished = false;
                unpublished++;
            }
        }

        var result = new RoomCatalogSyncResult(added, updated, unpublished);

        if (result.HasChanges)
        {
            await _roomRepository.SaveChangesAsync();
        }

        return result;
    }

    private static void Validate(RoomManifest manifest)
    {
        var name = string.IsNullOrWhiteSpace(manifest.Slug) ? "<no slug>" : manifest.Slug;

        if (string.IsNullOrWhiteSpace(manifest.Slug)
            || string.IsNullOrWhiteSpace(manifest.Title)
            || string.IsNullOrWhiteSpace(manifest.Description)
            || string.IsNullOrWhiteSpace(manifest.Image))
        {
            throw new InvalidOperationException(
                $"Room manifest '{name}' must have a slug, title, description and image.");
        }

        if (manifest.ContainerPort is < 1 or > 65535)
        {
            throw new InvalidOperationException(
                $"Room manifest '{name}' has an invalid container port {manifest.ContainerPort}.");
        }

        if (manifest.Points < 0)
        {
            throw new InvalidOperationException(
                $"Room manifest '{name}' cannot have negative points.");
        }

        if (manifest.StartingAccount is { } account
            && (string.IsNullOrWhiteSpace(account.Username) || string.IsNullOrWhiteSpace(account.Password)))
        {
            throw new InvalidOperationException(
                $"Room manifest '{name}' has a starting account without a username or password.");
        }
    }

    private static Room CreateRoom(RoomManifest manifest)
    {
        return new Room
        {
            Slug = manifest.Slug,
            Title = manifest.Title,
            Description = manifest.Description,
            Category = manifest.Category,
            Difficulty = manifest.Difficulty,
            Points = manifest.Points,
            Image = manifest.Image,
            ContainerPort = manifest.ContainerPort,
            IsPublished = manifest.IsPublished,
            StartingUsername = manifest.StartingAccount?.Username,
            StartingPassword = manifest.StartingAccount?.Password
        };
    }

    /// <summary>Copies the manifest onto the room. Returns true if any value changed.</summary>
    private static bool ApplyManifest(Room room, RoomManifest manifest)
    {
        var changed = room.Title != manifest.Title
            || room.Description != manifest.Description
            || room.Category != manifest.Category
            || room.Difficulty != manifest.Difficulty
            || room.Points != manifest.Points
            || room.Image != manifest.Image
            || room.ContainerPort != manifest.ContainerPort
            || room.IsPublished != manifest.IsPublished
            || room.StartingUsername != manifest.StartingAccount?.Username
            || room.StartingPassword != manifest.StartingAccount?.Password;

        if (!changed)
        {
            return false;
        }

        room.Title = manifest.Title;
        room.Description = manifest.Description;
        room.Category = manifest.Category;
        room.Difficulty = manifest.Difficulty;
        room.Points = manifest.Points;
        room.Image = manifest.Image;
        room.ContainerPort = manifest.ContainerPort;
        room.IsPublished = manifest.IsPublished;
        room.StartingUsername = manifest.StartingAccount?.Username;
        room.StartingPassword = manifest.StartingAccount?.Password;

        return true;
    }
}
