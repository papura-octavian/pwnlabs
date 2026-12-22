using Microsoft.Extensions.Options;
using Pwnlabs.Application.Rooms.Catalog;
using Pwnlabs.Application.Rooms.Teacher;
using Pwnlabs.Infrastructure.Rooms;

namespace Pwnlabs.Api.Startup;

public static class RoomCatalogStartup
{
    /// <summary>
    /// Turns RoomCatalog:ManifestsPath into an absolute path. A relative value is read
    /// from the API's content root (server/src/Pwnlabs.Api), not from the shell's current folder.
    /// </summary>
    public static IServiceCollection ResolveRoomCatalogPath(this IServiceCollection services, string contentRootPath)
    {
        services.PostConfigure<RoomCatalogOptions>(options =>
        {
            if (!string.IsNullOrWhiteSpace(options.ManifestsPath))
            {
                options.ManifestsPath = Path.GetFullPath(options.ManifestsPath, contentRootPath);
            }
        });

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

    /// <summary>Syncs the Rooms table with the room manifests before the API starts serving requests.</summary>
    public static async Task SyncRoomCatalogAsync(this WebApplication app)
    {
        var options = app.Services.GetRequiredService<IOptions<RoomCatalogOptions>>().Value;

        if (!options.SyncOnStartup)
        {
            return;
        }

        // DbContext is scoped (one per request); at startup there is no request, so make a scope.
        using var scope = app.Services.CreateScope();
        var sync = scope.ServiceProvider.GetRequiredService<IRoomCatalogSync>();

        var result = await sync.SyncAsync(app.Lifetime.ApplicationStopping);

        app.Logger.LogInformation(
            "Room catalogue synced from {Path}: {Added} added, {Updated} updated, {Unpublished} unpublished",
            options.ManifestsPath, result.Added, result.Updated, result.Unpublished);
    }
}
