using System.Text;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Ai;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Rooms.Teacher;

public interface IRoomVerifier
{
    /// <summary>Starts the room under the same restrictions as a student's lab and solves it. The log says what happened.</summary>
    Task<(bool Passed, RoomVerification Verification)> VerifyAsync(Room room, StringBuilder log, CancellationToken ct);

    /// <summary>Solves a room with another AI model than its own. False also when the room has no solver.</summary>
    /// <param name="teacherId">Who wants to use it, and pays when it answers through a key.</param>
    Task<bool> SolveWithAsync(Room room, ChosenModel model, Guid teacherId, StringBuilder log, CancellationToken ct);
}

public class RoomVerifier(
    ILabOrchestrator orchestrator,
    IFlagGenerator flags,
    IRoomProbe probe,
    IAiRoutes aiRoutes,
    IOptions<TeacherRoomOptions> options) : IRoomVerifier
{
    // A model does not answer the same way twice, so one bad answer is not the end.
    private const int ModelTries = 2;

    public async Task<bool> SolveWithAsync(Room room, ChosenModel model, Guid teacherId, StringBuilder log, CancellationToken ct)
    {
        if (room.SolverImage is null) return false;
        for (var copy = 1; copy <= ModelTries; copy++)
        {
            if (await TestCopyAsync(room, copy, log, ct, model, teacherId)) return true;
        }

        return false;
    }

    public async Task<(bool Passed, RoomVerification Verification)> VerifyAsync(Room room, StringBuilder log, CancellationToken ct)
    {
        if (room.UsesAi && room.OwnerId is null && !await aiRoutes.HasModelAsync(room))
        {
            log.AppendLine("Built. It was not started, because this server has no AI model yet.");
            return (true, RoomVerification.NotTested);
        }

        // Twice, because a room with its flags written in the code would pass once. The rooms of the store
        // went through that before they got there.
        var copies = room.SolverImage is null || room.OwnerId is null ? 1 : 2;
        for (var copy = 1; copy <= copies; copy++)
        {
            if (!await TestCopyAsync(room, copy, log, ct)) return (false, RoomVerification.NotTested);
        }

        if (room.OwnerId is null) return (true, RoomVerification.Automatic);

        if (room.SolverImage is null)
        {
            log.AppendLine("There is no solve.py. Start the room and find every flag once to use it in a session.");
            return (true, RoomVerification.NotTested);
        }

        log.AppendLine("solve.py solved both copies, each with its own flags.");
        return (true, RoomVerification.Automatic);
    }

    /// <summary>If installing the room also solves it. A model does not answer the same way twice and a duel takes long, so
    /// for those rooms of the store it is enough that they start.</summary>
    public static bool UsesSolver(Room room) => room.OwnerId is not null || room is { UsesAi: false, Players: 1 };

    /// <param name="model">Another AI model than the one of the room.</param>
    private async Task<bool> TestCopyAsync(Room room, int copy, StringBuilder log, CancellationToken ct, ChosenModel? model = null, Guid? teacherId = null)
    {
        var labId = Guid.CreateVersion7();
        string[] VariablesOf(string key) => room.Players == 1 ? [key] : [$"p1_{key}", $"p2_{key}"];
        var values = room.Flags.SelectMany(f => VariablesOf(f.Key))
            .ToDictionary(key => key, _ => flags.Generate());
        var owner = teacherId ?? room.OwnerId ?? Guid.Empty;
        var ai = room.UsesAi ? await aiRoutes.GetAsync(model ?? aiRoutes.UsualOf(room), owner, [owner], null) : null;

        var started = await orchestrator.StartLabAsync(new LabSpec(labId, room.OwnerId ?? Guid.Empty, room.Image, room.ContainerPort, values,
            LabCompanion.Of(room), ai, room.Players, NeedsRoot: room.NeedsRoot));
        try
        {
            if (!await probe.AnswersAsync(started.ContainerPort, TimeSpan.FromSeconds(options.Value.StartTimeoutSeconds), ct))
            {
                log.AppendLine($"Copy {copy}: the room did not answer on port {room.ContainerPort} within {options.Value.StartTimeoutSeconds} seconds.");
                log.AppendLine("A lab has a read-only file system (only /tmp can be written), no root rights unless room.json has \"needsRoot\": true, and no internet. Output of the room:");
                log.AppendLine(await orchestrator.GetLogsAsync(started.ContainerId));
                return false;
            }

            log.AppendLine($"Copy {copy}: the room started and answers.");
            if (room.SolverImage is null || (model is null && !UsesSolver(room))) return true;

            var output = await orchestrator.RunSolverAsync(labId, room.SolverImage, room.ContainerPort,
                TimeSpan.FromSeconds(model is null ? options.Value.SolverTimeoutSeconds : options.Value.ModelTestTimeoutSeconds), ct);

            // In a duel only one of the two can win, so a flag counts when either of them has it.
            var missing = room.Flags.Select(f => f.Key)
                .Where(key => !VariablesOf(key).Any(name => output.Contains(values[name]))).ToList();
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
