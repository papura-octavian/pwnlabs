using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Server;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Infrastructure.Ai;

/// <summary>Has a connection of its own to the database, because it is also asked while the page of a teacher reads from it.</summary>
public class ServerAiReader(IServiceScopeFactory scopes, ISecretBox box, IOptions<LabOptions> options) : IServerAi
{
    public async Task<ServerModels?> GetAsync()
    {
        await using var scope = scopes.CreateAsyncScope();
        var settings = await scope.ServiceProvider.GetRequiredService<IServerSettingsRepository>().GetAsync();
        if (settings.AiAddress is { } address)
        {
            var key = settings.AiLockedKey is { } locked ? box.Open(locked, AiSecrets.Key) : null;
            return new ServerModels(new AiSource(settings.AiFormat, address, key, OnInternet: false), IsElsewhere: true);
        }

        if (!options.Value.HasAi) return null;

        // The setting is the address a container uses. For this process, the computer itself is 127.0.0.1.
        var here = new UriBuilder(options.Value.AiBaseUrl);
        if (here.Host == "host.docker.internal") here.Host = "127.0.0.1";
        return new ServerModels(new AiSource(AiFormat.Ollama, here.Uri.ToString().TrimEnd('/'), null, OnInternet: false), IsElsewhere: false);
    }
}
