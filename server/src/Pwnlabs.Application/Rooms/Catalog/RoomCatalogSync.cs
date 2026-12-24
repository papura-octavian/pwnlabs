using System.Text.RegularExpressions;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Rooms.Catalog;

public partial class RoomCatalogSync : IRoomCatalogSync
{
    // A flag key becomes part of an environment variable name (PWNLABS_FLAG_<KEY>),
    // so it is kept to lower-case letters, digits and underscores.
    [GeneratedRegex("^[a-z][a-z0-9_]{0,31}$")]
    private static partial Regex FlagKeyPattern();

    // A companion name is used as a host name on the lab's private network.
    [GeneratedRegex("^[a-z][a-z0-9-]{0,31}$")]
    private static partial Regex CompanionNamePattern();

    // A topic is one short name. Teachers filter by it as one word, so it holds no commas.
    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9 .+-]{0,39}$")]
    private static partial Regex TopicPattern();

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
                // Built from the store, not from this folder: it has its own versions.
                if (room.StoreSlug is not null) continue;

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
            if (room.IsPublished && room.StoreSlug is null && !manifestSlugs.Contains(room.Slug))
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

    internal static void Validate(RoomManifest manifest)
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

        if (manifest.Players is < 1 or > 2)
        {
            throw new InvalidOperationException($"Room manifest '{name}' can have 1 or 2 players.");
        }

        if (manifest.Topic is not null && !TopicPattern().IsMatch(manifest.Topic))
        {
            throw new InvalidOperationException(
                $"Room manifest '{name}' has an invalid topic. Use one short name, for example \"SQL injection\".");
        }

        if (manifest.Points < 0)
        {
            throw new InvalidOperationException(
                $"Room manifest '{name}' cannot have negative points.");
        }

        if (manifest.Version < 1)
        {
            throw new InvalidOperationException($"Room manifest '{name}': version must be 1 or more, or left out.");
        }

        if (manifest.UsualMemoryMb <= 0)
        {
            throw new InvalidOperationException(
                $"Room manifest '{name}': usualMemoryMb must be above 0, or left out.");
        }

        if (manifest.StartingAccount is { } account
            && (string.IsNullOrWhiteSpace(account.Username) || string.IsNullOrWhiteSpace(account.Password)))
        {
            throw new InvalidOperationException(
                $"Room manifest '{name}' has a starting account without a username or password.");
        }

        if (manifest.Flags.Count == 0)
        {
            throw new InvalidOperationException(
                $"Room manifest '{name}' must declare at least one flag.");
        }

        foreach (var flag in manifest.Flags)
        {
            if (!FlagKeyPattern().IsMatch(flag.Key))
            {
                throw new InvalidOperationException(
                    $"Room manifest '{name}' has an invalid flag key '{flag.Key}'. " +
                    "Use 1-32 lower-case letters, digits or underscores, starting with a letter.");
            }

            if (string.IsNullOrWhiteSpace(flag.Title) || string.IsNullOrWhiteSpace(flag.Hint))
            {
                throw new InvalidOperationException(
                    $"Room manifest '{name}' has flag '{flag.Key}' without a title or hint.");
            }
        }

        var duplicateKey = manifest.Flags
            .GroupBy(f => f.Key)
            .FirstOrDefault(g => g.Count() > 1);

        if (duplicateKey is not null)
        {
            throw new InvalidOperationException(
                $"Room manifest '{name}' declares the flag '{duplicateKey.Key}' more than once.");
        }

        var companions = manifest.Companions ?? [];

        foreach (var companion in companions)
        {
            if (!CompanionNamePattern().IsMatch(companion.Name) || string.IsNullOrWhiteSpace(companion.Image))
            {
                throw new InvalidOperationException(
                    $"Room manifest '{name}' has an invalid companion '{companion.Name}'. " +
                    "It needs an image and a name of lower-case letters, digits or dashes.");
            }
        }

        if (companions.Select(c => c.Name).Distinct().Count() != companions.Count)
        {
            throw new InvalidOperationException(
                $"Room manifest '{name}' uses the same companion name more than once.");
        }

        foreach (var companion in companions)
        {
            // Follow the machines in front of it: the way must end at the main container.
            var front = companion;
            for (var steps = 0; front.Behind is not null; steps++)
            {
                front = companions.FirstOrDefault(c => c.Name == front.Behind);
                if (front is null || steps > companions.Count)
                {
                    throw new InvalidOperationException(
                        $"Room manifest '{name}': the companion '{companion.Name}' is not reachable from the main container.");
                }
            }
        }

        var given = companions.SelectMany(c => c.Flags ?? []).ToList();
        if (given.Distinct().Count() != given.Count || given.Any(key => manifest.Flags.All(f => f.Key != key))
            || (given.Count > 0 && manifest.Players > 1))
        {
            throw new InvalidOperationException(
                $"Room manifest '{name}': a flag of a companion must be one of the room's flags, on one machine only, and not in a duel.");
        }
    }

    internal static Room CreateRoom(RoomManifest manifest)
    {
        var room = new Room
        {
            Slug = manifest.Slug,
            Title = manifest.Title,
            Description = manifest.Description,
            Category = manifest.Category,
            Topic = manifest.Topic,
            Difficulty = manifest.Difficulty,
            Points = manifest.Points,
            Image = manifest.Image,
            ContainerPort = manifest.ContainerPort,
            IsPublished = manifest.IsPublished,
            StartingUsername = manifest.StartingAccount?.Username,
            StartingPassword = manifest.StartingAccount?.Password,
            Companions = ToCompanions(manifest),
            UsesAi = manifest.UsesAi,
            Players = manifest.Players,
            NeedsKali = manifest.NeedsKali,
            UsualMemoryMb = manifest.UsualMemoryMb,
            Version = manifest.Version
        };

        ApplyFlags(room, manifest.Flags);

        return room;
    }

    private static List<RoomCompanion> ToCompanions(RoomManifest manifest) =>
        (manifest.Companions ?? [])
            .Select(c => new RoomCompanion { Name = c.Name, Image = c.Image, Behind = c.Behind, Flags = [.. c.Flags ?? []], MemoryMb = c.MemoryMb })
            .ToList();

    private static (string, string, string?, string, int?) Key(RoomCompanion c) =>
        (c.Name, c.Image, c.Behind, string.Join(',', c.Flags), c.MemoryMb);

    /// <summary>Copies the manifest onto the room. Returns true if any value changed.</summary>
    internal static bool ApplyManifest(Room room, RoomManifest manifest)
    {
        var changed = room.Title != manifest.Title
            || room.Description != manifest.Description
            || room.Category != manifest.Category
            || room.Topic != manifest.Topic
            || room.Difficulty != manifest.Difficulty
            || room.Points != manifest.Points
            || room.Image != manifest.Image
            || room.ContainerPort != manifest.ContainerPort
            || room.IsPublished != manifest.IsPublished
            || room.StartingUsername != manifest.StartingAccount?.Username
            || room.StartingPassword != manifest.StartingAccount?.Password
            || room.UsesAi != manifest.UsesAi
            || room.Players != manifest.Players
            || room.NeedsKali != manifest.NeedsKali
            || room.UsualMemoryMb != manifest.UsualMemoryMb
            || room.Version != manifest.Version
            || !room.Companions.Select(Key).SequenceEqual(ToCompanions(manifest).Select(Key));

        // Flags are matched by key, so a renamed title keeps the same row (and the progress on it).
        var flagsChanged = ApplyFlags(room, manifest.Flags);

        if (!changed)
        {
            return flagsChanged;
        }

        room.Title = manifest.Title;
        room.Description = manifest.Description;
        room.Category = manifest.Category;
        room.Topic = manifest.Topic;
        room.Difficulty = manifest.Difficulty;
        room.Points = manifest.Points;
        room.Image = manifest.Image;
        room.ContainerPort = manifest.ContainerPort;
        room.IsPublished = manifest.IsPublished;
        room.StartingUsername = manifest.StartingAccount?.Username;
        room.StartingPassword = manifest.StartingAccount?.Password;
        room.Companions = ToCompanions(manifest);
        room.UsesAi = manifest.UsesAi;
        room.Players = manifest.Players;
        room.NeedsKali = manifest.NeedsKali;
        room.UsualMemoryMb = manifest.UsualMemoryMb;
        room.Version = manifest.Version;

        return true;
    }

    /// <summary>
    /// Makes the room's flags match the manifest: adds new keys, updates title, hint and order,
    /// and removes keys the manifest no longer has. Returns true if anything changed.
    /// </summary>
    private static bool ApplyFlags(Room room, IReadOnlyList<RoomFlagManifest> manifestFlags)
    {
        var changed = false;
        var keys = manifestFlags.Select(f => f.Key).ToHashSet();

        // Removing a flag from the collection deletes its row (and the captures of it).
        var removed = room.Flags.RemoveAll(f => !keys.Contains(f.Key));
        changed |= removed > 0;

        for (var order = 0; order < manifestFlags.Count; order++)
        {
            var wanted = manifestFlags[order];
            var flag = room.Flags.FirstOrDefault(f => f.Key == wanted.Key);

            if (flag is null)
            {
                room.Flags.Add(new RoomFlag
                {
                    RoomId = room.Id,
                    Key = wanted.Key,
                    Title = wanted.Title,
                    Hint = wanted.Hint,
                    Order = order
                });
                changed = true;
                continue;
            }

            if (flag.Title != wanted.Title || flag.Hint != wanted.Hint || flag.Order != order)
            {
                flag.Title = wanted.Title;
                flag.Hint = wanted.Hint;
                flag.Order = order;
                changed = true;
            }
        }

        // Keep the in-memory list in manifest order too.
        room.Flags.Sort((a, b) => a.Order.CompareTo(b.Order));

        return changed;
    }
}
