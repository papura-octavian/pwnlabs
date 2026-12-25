using Microsoft.EntityFrameworkCore;
using Pwnlabs.Infrastructure.Persistence;
using Pwnlabs.Infrastructure.Security;

namespace Pwnlabs.Api.Startup;

/// <summary>
/// What an installed pwnlabs does by itself and a developer does by hand: the tables, the certificate and the
/// pages. Installed by pwnlabs.ps1 or pwnlabs.sh, set in appsettings.Production.json.
/// </summary>
public static class Installation
{
    /// <summary>Uses the certificate of the installation, unless Kestrel:Certificates:Default names another one.</summary>
    public static void UseOwnCertificate(this WebApplicationBuilder builder)
    {
        var file = builder.Configuration["Https:SelfSignedFile"];
        if (string.IsNullOrEmpty(file) || builder.Configuration["Kestrel:Certificates:Default:Path"] is { Length: > 0 }) return;

        var addresses = $"{builder.Configuration["Urls"]};{builder.Configuration["Server:PublicUrl"]}";
        var hosts = addresses.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(address => new Uri(address).Host).Append("localhost").Distinct().ToList();

        var certificate = SelfSignedCertificate.GetOrCreate(Path.GetFullPath(file, builder.Environment.ContentRootPath), hosts, DateTimeOffset.UtcNow);
        builder.WebHost.ConfigureKestrel(server => server.ConfigureHttpsDefaults(https => https.ServerCertificate = certificate));
    }

    /// <summary>Creates or updates the tables before anything reads them.</summary>
    public static async Task UpdateDatabaseAsync(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>("Database:UpdateAtStart")) return;

        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<PwnlabsDbContext>().Database.MigrateAsync();
    }

    /// <summary>Serves the built client from wwwroot. In development `ng serve` does it, and the folder is missing.</summary>
    public static void UseClientFiles(this WebApplication app)
    {
        if (!HasClient(app)) return;

        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = CacheFor(context.File.Name)
        });
    }

    /// <summary>Every address that is not a file, the API or a hub belongs to the router of the client.</summary>
    public static void MapClient(this WebApplication app)
    {
        if (!HasClient(app)) return;

        app.MapFallback("/api/{**rest}", () => Results.NotFound());
        app.MapFallback("/hubs/{**rest}", () => Results.NotFound());
        app.MapFallbackToFile("index.html", new StaticFileOptions
        {
            OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache"
        });
    }

    // main-ABCD1234.js: another content gets another name, so it never changes. The rest is asked for again.
    private static string CacheFor(string name) =>
        System.Text.RegularExpressions.Regex.IsMatch(name, @"-[A-Z0-9]{8}\.\w+$") ? "public, max-age=31536000, immutable" : "no-cache";

    private static bool HasClient(WebApplication app) => app.Environment.WebRootFileProvider.GetFileInfo("index.html").Exists;
}
