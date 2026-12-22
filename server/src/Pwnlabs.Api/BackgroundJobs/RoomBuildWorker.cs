using Pwnlabs.Application.Rooms.Teacher;

namespace Pwnlabs.Api.BackgroundJobs;

/// <summary>Builds and tests uploaded rooms, one at a time, so a build does not slow down a lesson too much.</summary>
public class RoomBuildWorker(IServiceScopeFactory scopes, IRoomJobQueue queue, ILogger<RoomBuildWorker> logger) : BackgroundService
{
    // Hosted services start before the API accepts requests, so no new upload can be mistaken for an old one.
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await RunAsync(service => service.FailInterruptedAsync());
        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in queue.ReadAllAsync(stoppingToken))
        {
            await RunAsync(service => service.ProcessAsync(job, stoppingToken));
        }
    }

    private async Task RunAsync(Func<ITeacherRoomService, Task> work)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await work(scope.ServiceProvider.GetRequiredService<ITeacherRoomService>());
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "A room could not be processed");
        }
    }
}
