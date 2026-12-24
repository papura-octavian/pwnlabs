using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Rooms.Catalog;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Rooms.Teacher;

/// <summary>The names of the images this server builds from packages.</summary>
public static class RoomImages
{
    private const string Store = "pwnlabs-store/", Teacher = "pwnlabs-teacher/";

    /// <param name="part">Empty for the room itself, or the name of another machine.</param>
    public static string NameOf(Room room, string version, string part = "") =>
        $"{(room.OwnerId is null ? Store : Teacher)}{room.Slug}{(part == "" ? "" : "-" + part)}:{version}";

    /// <summary>The images that belong to this room alone and can go away with it.</summary>
    public static List<string> Built(Room room) =>
        room.Companions.Select(c => c.Image).Append(room.Image).Append(room.SolverImage ?? "")
            .Where(image => image.StartsWith(Store) || image.StartsWith(Teacher)).Distinct().ToList();

    /// <summary>Throws ConflictException with the reason when the room cannot be built here.</summary>
    public static void Check(RoomPackage package)
    {
        try
        {
            RoomCatalogSync.Validate(package.Manifest);
        }
        catch (InvalidOperationException ex)
        {
            throw new ConflictException(ex.Message);
        }

        if (package.Manifest.Companions?.FirstOrDefault(c => !c.Image.StartsWith("pwnlabs/", StringComparison.Ordinal)) is { } foreign)
        {
            throw new ConflictException($"The companion '{foreign.Name}' uses '{foreign.Image}'. Companions can only use pwnlabs/ images.");
        }
    }
}
