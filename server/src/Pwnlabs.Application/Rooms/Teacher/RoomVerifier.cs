using System.Text;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Labs;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Rooms.Teacher;

public interface IRoomVerifier
{
    /// <summary>Starts the room under the same restrictions as a student's lab and solves it. The log says what happened.</summary>
    Task<(bool Passed, RoomVerification Verification)> VerifyAsync(Room room, StringBuilder log, CancellationToken ct);
}

public class RoomVerifier(
    ILabOrchestrator orchestrator,
    IFlagGenerator flags,
    IRoomProbe probe,
    IOptions<TeacherRoomOptions> options,
    IOptions<LabOptions> labOptions) : IRoomVerifier
{
    public async Task<(bool Passed, RoomVerification Verification)> VerifyAsync(Room room, StringBuilder log, CancellationToken ct)
    {
        // Twice, because a room with its flags written in the code would pass once.
        var copies = room.SolverImage is null ? 1 : 2;
        for (var copy = 1; copy <= copies; copy++)
        {
            if (!await TestCopyAsync(room, copy, log, ct)) return (false, RoomVerification.NotTested);
        }

        if (room.SolverImage is null)
        {
            log.AppendLine("There is no solve.py. Start the room and find every flag once to use it in a session.");
            return (true, RoomVerification.NotTested);
        }

        log.AppendLine("solve.py solved both copies, each with its own flags.");
        return (true, RoomVerification.Automatic);
    }

    private async Task<bool> TestCopyAsync(Room room, int copy, StringBuilder log, CancellationToken ct)
    {
        var labId = Guid.CreateVersion7();
        var values = room.Flags.ToDictionary(f => f.Key, _ => flags.Generate());
        var limits = labOptions.Value;
        var ai = room.UsesAi ? new LabAi(limits.AiBaseUrl, limits.AiModel) : null;

        if (ai is not null && (ai.BaseUrl == "" || ai.Model == ""))
        {
            log.AppendLine("The room needs an AI model, and this server has none configured.");
            return false;
        }

        var started = await orchestrator.StartLabAsync(new LabSpec(labId, room.OwnerId ?? Guid.Empty, room.Image, room.ContainerPort, values,
            room.Companions.Select(c => new LabCompanion(c.Name, c.Image)).ToList(), ai));
        try
        {
            if (!await probe.AnswersAsync(started.ContainerPort, TimeSpan.FromSeconds(options.Value.StartTimeoutSeconds), ct))
            {
                log.AppendLine($"Copy {copy}: the room did not answer on port {room.ContainerPort} within {options.Value.StartTimeoutSeconds} seconds.");
                log.AppendLine("A lab has a read-only file system (only /tmp can be written), no root rights and no internet. Output of the room:");
                log.AppendLine(await orchestrator.GetLogsAsync(started.ContainerId));
                return false;
            }

            log.AppendLine($"Copy {copy}: the room started and answers.");
            if (room.SolverImage is null) return true;

            var output = await orchestrator.RunSolverAsync(labId, room.SolverImage, room.ContainerPort,
                TimeSpan.FromSeconds(options.Value.SolverTimeoutSeconds), ct);

            var missing = room.Flags.Where(f => !output.Contains(values[f.Key])).Select(f => f.Key).ToList();
            if (missing.Count == 0)
            {
                log.AppendLine($"Copy {copy}: solve.py found every flag.");
                return true;
            }

            log.AppendLine($"Copy {copy}: solve.py did not print these flags: {string.Join(", ", missing)}. Its output:");
            log.AppendLine(output);
            return false;
        }
        finally
        {
            await orchestrator.StopLabAsync(started.ContainerId);
        }
    }
}
