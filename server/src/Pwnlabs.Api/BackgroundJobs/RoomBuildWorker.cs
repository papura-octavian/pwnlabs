using Pwnlabs.Application.Rooms.Models;
using Pwnlabs.Application.Rooms.Teacher;

namespace Pwnlabs.Api.BackgroundJobs;

/// <summary>Builds and tests rooms and tries AI models in them, one at a time, so that a lesson is not slowed down too much.</summary>
public class RoomBuildWorker(IServiceScopeFactory scopes, IRoomJobQueue queue, ILogger<RoomBuildWorker> logger) : BackgroundService
{
    // Hosted services start before the API accepts requests, so no new upload can be mistaken for an old one.
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await RunAsync(services => services.GetRequiredService<ITeacherRoomService>().FailInterruptedAsync());
        await RunAsync(services => services.GetRequiredService<IRoomModelService>().FailInterruptedAsync());
        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in queue.ReadAllAsync(stoppingToken))
        {
            await RunAsync(services => job switch
            {
                ModelJob model => services.GetRequiredService<IRoomModelService>().ProcessAsync(model, stoppingToken),
                RoomJob room => services.GetRequiredService<ITeacherRoomService>().ProcessAsync(room, stoppingToken),
                _ => throw new InvalidOperationException($"Nobody does a {job.GetType().Name}.")
            });
        }
    }

    private async Task RunAsync(Func<IServiceProvider, Task> work)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await work(scope.ServiceProvider);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "A room could not be processed");
        }
    }
}
