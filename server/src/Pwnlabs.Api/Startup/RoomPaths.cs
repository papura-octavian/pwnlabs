using Pwnlabs.Application.Rooms.Teacher;

namespace Pwnlabs.Api.Startup;

public static class RoomPaths
{
    /// <summary>
    /// Turns the folders in the configuration into absolute paths. A relative value is read
    /// from the API's content root (server/src/Pwnlabs.Api), not from the shell's current folder.
    /// </summary>
    public static IServiceCollection ResolveRoomPaths(this IServiceCollection services, string contentRootPath)
    {
        services.PostConfigure<TeacherRoomOptions>(options =>
            options.TemplatePath = Path.GetFullPath(options.TemplatePath, contentRootPath));

        services.PostConfigure<RoomStoreOptions>(options =>
        {
            if (options.Index != "" && !options.Index.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                options.Index = Path.GetFullPath(options.Index, contentRootPath);
            }
        });

        return services;
    }
}
