using Pwnlabs.Application.Auth;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Sessions;

namespace Pwnlabs.Api.BackgroundJobs;

public class LabExpirationWorker : BackgroundService
{
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly ILogger<LabExpirationWorker> _logger;
    public LabExpirationWorker(
        IServiceScopeFactory serviceScopeFactory,
        ILogger<LabExpirationWorker> logger
    )
    {
        _serviceScopeFactory = serviceScopeFactory;
        _logger = logger;
    }

    // Before the API accepts requests: a lab that is just being started has no row or no container
    // yet, and would look like a leftover.
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = _serviceScopeFactory.CreateAsyncScope();

            await scope.ServiceProvider.GetRequiredService<ILabService>().ReconcileAsync();
            await scope.ServiceProvider.GetRequiredService<IDesktopService>().ReconcileAsync();

            _logger.LogInformation("Lab reconciliation completed");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lab reconciliation failed");
        }

        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = _serviceScopeFactory.CreateAsyncScope();
                var labService = scope.ServiceProvider.GetRequiredService<ILabService>();

                var count = await labService.ExpireLabsAsync();

                var closed = await scope.ServiceProvider.GetRequiredService<ISessionService>().CloseFinishedAsync();
                var idle = await scope.ServiceProvider.GetRequiredService<IDesktopService>().StopIdleAsync();
                if (idle > 0)
                {
                    _logger.LogInformation("Stopped {Count} desktops nobody used", idle);
                }

                if (closed > 0)
                {
                    _logger.LogInformation("Closed {Count} finished sessions", closed);
                }

                if (count > 0)
                {
                    _logger.LogInformation("Expired {Count} labs", count);
                }

                await scope.ServiceProvider.GetRequiredService<IAuthService>().DeleteExpiredTokensAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lab expiration failed");
            }
        }
    }
}
