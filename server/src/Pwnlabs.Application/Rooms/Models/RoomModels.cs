using System.Diagnostics;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Server;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Rooms.Models;

public interface IRoomModels
{
    /// <summary>Downloads the AI model a room was tested with, unless the server has it. Returns a line for the log.
    /// Throws ConflictException with the reason when that is not possible.</summary>
    /// <param name="report">Gets what happens now, at most once a second.</param>
    Task<string> BringAsync(Room room, Func<string, Task> report, CancellationToken ct);

    /// <summary>The same for a model by its name.</summary>
    Task DownloadAsync(string model, Func<string, Task> report, CancellationToken ct);
}

/// <summary>Brings the AI models of the rooms to the server.</summary>
public class RoomModels(IAiModels models, IServerCapacity capacity, IOptions<LabOptions> options) : IRoomModels
{
    public async Task<string> BringAsync(Room room, Func<string, Task> report, CancellationToken ct)
    {
        var model = options.Value.AiModelOf(room);
        var elsewhere = await models.AreElsewhereAsync();
        if (!(options.Value.HasAi || elsewhere) || model == "") return "This server has no AI model configured, so the room cannot be started yet.";

        var installed = await models.GetAsync(ct);
        if (elsewhere && installed is null) return "The computer that runs the AI models does not answer now.";
        if (installed is null) return $"Ollama does not answer on this server. Install it, then bring {model} from the page Rooms.";
        if (installed.Any(m => m.Is(model))) return $"The AI model {model} is on the server.";

        if (elsewhere) return $"The computer that runs the AI models does not have {model} yet. The owner can download it there.";

        // The rooms of the store were read by somebody before they got there. An uploaded room could name any model, of any size.
        if (room.OwnerId is not null && options.Value.AiModels.All(m => m.Name != model))
        {
            throw new ConflictException($"The room uses the AI model {model}, which is not on the server. The owner can bring it there with: ollama pull {model}");
        }

        await DownloadAsync(model, report, ct);
        return $"Downloaded the AI model {model}.";
    }

    public async Task DownloadAsync(string model, Func<string, Task> report, CancellationToken ct)
    {
        long checkedMb = options.Value.AiModels.FirstOrDefault(m => m.Name == model)?.SizeMb ?? 0;
        await capacity.CheckDiskAsync(checkedMb);
        await report($"Downloading the AI model {model}...");

        var clock = Stopwatch.StartNew();
        await models.PullAsync(model, async (done, total) =>
        {
            // Only Ollama knows the size of a model that is not in the settings.
            if (total > checkedMb)
            {
                checkedMb = total;
                await capacity.CheckDiskAsync(total - done);
            }

            if (clock.ElapsedMilliseconds < 1000) return;
            clock.Restart();
            await report($"Downloading the AI model {model}: {100 * done / total}% of {total / 1024.0:0.0} GB");
        }, ct);
    }
}
