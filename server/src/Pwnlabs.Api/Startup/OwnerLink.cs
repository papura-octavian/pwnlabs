using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Auth;
using Pwnlabs.Application.Server;

namespace Pwnlabs.Api.Startup;

/// <summary>Shows the link that creates the owner, as long as the installation has none.</summary>
public class OwnerLink(IServiceScopeFactory scopes, OwnerSetup setup, IOptions<ServerOptions> options, ILogger<OwnerLink> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            if (await scope.ServiceProvider.GetRequiredService<IUserRepository>().GetOwnerAsync() is not null) return;

            logger.LogWarning("This pwnlabs has no owner yet. Open this link to create the first account. It works once, until pwnlabs stops:\n\n      {Link}\n",
                $"{options.Value.PublicUrl.TrimEnd('/')}/invite/{setup.Token}");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The owner of this installation could not be read from the database");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
