using System.Text.RegularExpressions;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Rooms.Catalog;

/// <summary>Checks a room.json and puts it into a room.</summary>
public static partial class RoomManifests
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

    // The name of a model in Ollama, for example "qwen3.5:9b" or "hf.co/someone/some-model:Q4_K_M".
    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._/:-]{0,99}$")]
    private static partial Regex AiModelPattern();

    /// <summary>Throws InvalidOperationException with the reason when the room cannot be used.</summary>
    public static void Validate(RoomManifest manifest)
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

        // Each port is one more process in the container that connects Kali to the lab.
        var ports = manifest.Ports ?? [];
        if (ports.Count > 20 || ports.Distinct().Count() != ports.Count || ports.Any(p => p is < 1 or > 65535)
            || (ports.Count > 0 && (!ports.Contains(manifest.ContainerPort) || manifest.Players != 1 || !manifest.NeedsKali)))
        {
            throw new InvalidOperationException(
                $"Room manifest '{name}': ports must be at most 20 different numbers from 1 to 65535, with containerPort among them, next to \"needsKali\": true, and not in a duel.");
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

        if (manifest.AiModel is not null && (!manifest.UsesAi || !AiModelPattern().IsMatch(manifest.AiModel)))
        {
            throw new InvalidOperationException(
                $"Room manifest '{name}': aiModel must be the name of a model in Ollama, for example \"qwen3.5:9b\", next to \"usesAi\": true.");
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

            if (string.IsNullOrWhiteSpace(flag.Title) || (string.IsNullOrWhiteSpace(flag.Hint) && !manifest.HiddenFlags))
            {
                throw new InvalidOperationException(
                    $"Room manifest '{name}' has flag '{flag.Key}' without a title or hint.");
            }

            if (manifest.HiddenFlags && !string.IsNullOrWhiteSpace(flag.Hint))
            {
                throw new InvalidOperationException(
                    $"Room manifest '{name}' has \"hiddenFlags\": true, so the flag '{flag.Key}' cannot have a hint.");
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

    public static Room CreateRoom(RoomManifest manifest)
    {
        var room = new Room { Slug = manifest.Slug, Title = manifest.Title, Description = manifest.Description, Image = manifest.Image };
        Apply(room, manifest);
        return room;
    }

    /// <summary>Copies the manifest onto the room. Its slug stays, because sessions and links use it.</summary>
    public static void Apply(Room room, RoomManifest manifest)
    {
        room.Title = manifest.Title;
        room.Description = manifest.Description;
        room.Category = manifest.Category;
        room.Topic = manifest.Topic;
        room.Difficulty = manifest.Difficulty;
        room.Points = manifest.Points;
        room.Image = manifest.Image;
        room.ContainerPort = manifest.ContainerPort;
        room.Ports = [.. manifest.Ports ?? []];
        room.IsPublished = manifest.IsPublished;
        room.StartingUsername = manifest.StartingAccount?.Username;
        room.StartingPassword = manifest.StartingAccount?.Password;
        room.Companions = (manifest.Companions ?? [])
            .Select(c => new RoomCompanion { Name = c.Name, Image = c.Image, Behind = c.Behind, Flags = [.. c.Flags ?? []], MemoryMb = c.MemoryMb, NeedsRoot = c.NeedsRoot })
            .ToList();
        room.UsesAi = manifest.UsesAi;
        room.AiModel = manifest.AiModel;
        room.Players = manifest.Players;
        room.NeedsKali = manifest.NeedsKali;
        room.NeedsRoot = manifest.NeedsRoot;
        room.HiddenFlags = manifest.HiddenFlags;
        room.UsualMemoryMb = manifest.UsualMemoryMb;
        room.Version = manifest.Version;

        // Flags are matched by key, so a renamed title keeps the same row and the progress on it.
        // Removing one from the list deletes its row and the captures of it.
        room.Flags.RemoveAll(f => manifest.Flags.All(wanted => wanted.Key != f.Key));
        for (var order = 0; order < manifest.Flags.Count; order++)
        {
            var wanted = manifest.Flags[order];
            var flag = room.Flags.FirstOrDefault(f => f.Key == wanted.Key);
            if (flag is null)
            {
                flag = new RoomFlag { RoomId = room.Id, Key = wanted.Key, Title = wanted.Title, Hint = wanted.Hint ?? "" };
                room.Flags.Add(flag);
            }

            (flag.Title, flag.Hint, flag.Order) = (wanted.Title, wanted.Hint ?? "", order);
        }

        room.Flags.Sort((a, b) => a.Order.CompareTo(b.Order));
    }
}
