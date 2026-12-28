using System.Text;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Rooms.Teacher;
using Pwnlabs.Application.Server;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Rooms.Models;

/// <param name="Current">The model new labs of this teacher use.</param>
/// <param name="WithKey">It answers through the API key of the teacher.</param>
/// <param name="Passed">For another model than the tested one: if pwnlabs solved this version of the room with it. Null when it did not try.</param>
/// <param name="HasOllama">False when Ollama does not answer, so nothing can be downloaded or tested.</param>
public record RoomModelResponse(string Current, bool WithKey, bool? Passed, bool HasOllama, List<ModelChoice> Choices, ModelTest? Test);

/// <param name="IsTested">The author of the room tested it with this one.</param>
/// <param name="SizeMb">Null when nobody knows it before the download.</param>
/// <param name="WithKey">Through the API key of the teacher; it then counts as here.</param>
public record ModelChoice(string Name, bool IsTested, bool IsHere, long? SizeMb, bool WithKey = false);

/// <param name="Status">Running or Failed.</param>
/// <param name="Text">What happens now, or why it failed.</param>
/// <param name="Log">What the solver wrote.</param>
public record ModelTest(string Model, bool WithKey, string Status, string Text, string? Log)
{
    /// <summary>Null when no other model is tried in this room.</summary>
    public static ModelTest? Of(InstalledRoom mine) => mine.NextAiModel is null ? null
        : new ModelTest(mine.NextAiModel, mine.NextAiWithKey, mine.AiTest.ToString(), mine.AiTestText ?? "", mine.AiTestLog);
}

public interface IRoomModelService
{
    Task<RoomModelResponse> GetAsync(Guid teacherId, string slug, CancellationToken ct);

    /// <summary>Changes the model of a room for one teacher. A model the room was not tested with is tried first, in the background.</summary>
    /// <param name="anyway">Use it although the test failed.</param>
    Task ChangeAsync(Guid teacherId, string slug, ChosenModel model, bool anyway, CancellationToken ct);

    /// <summary>Forgets a failed test: the room stays with the model it has.</summary>
    Task KeepAsync(Guid teacherId, string slug);

    /// <summary>Tries one model. Called by the background worker.</summary>
    Task ProcessAsync(ModelJob job, CancellationToken ct);
    Task FailInterruptedAsync();
}

/// <summary>
/// The AI model each teacher uses in a room of the store. A choice belongs to one teacher, and it counts only after
/// the room was solved with it: a model that is too weak or too careful makes a room impossible.
/// </summary>
public class RoomModelService(
    IRoomRepository rooms,
    IAiModels ollama,
    IRoomModels models,
    IRoomVerifier verifier,
    IRoomJobQueue queue,
    IAiRepository keys,
    IOptions<LabOptions> options) : IRoomModelService
{
    private const int MaxLog = 8_000;

    public async Task<RoomModelResponse> GetAsync(Guid teacherId, string slug, CancellationToken ct)
    {
        var mine = await FindAsync(teacherId, slug);
        var installed = await ollama.GetAsync(ct);
        var tested = options.Value.AiModelOf(mine.Room!);

        return new RoomModelResponse(mine.AiModel ?? tested, mine.AiWithKey, mine.AiModel is null ? null : mine.AiModelPassed, installed is not null,
            ChoicesOf(mine, tested, installed ?? [], await keys.GetKeyAsync(teacherId), await ollama.AreElsewhereAsync()), ModelTest.Of(mine));
    }

    public async Task ChangeAsync(Guid teacherId, string slug, ChosenModel model, bool anyway, CancellationToken ct)
    {
        var mine = await FindAsync(teacherId, slug);
        if (mine.AiTest == ModelTestStatus.Running) throw new ConflictException("Wait until the other model is tested.");

        var installed = await ollama.GetAsync(ct);
        if (installed is null && !model.WithKey) throw new ConflictException("Ollama does not answer on this server.");
        var tested = options.Value.AiModelOf(mine.Room!);
        var choice = ChoicesOf(mine, tested, installed ?? [], await keys.GetKeyAsync(teacherId), await ollama.AreElsewhereAsync()).FirstOrDefault(c => c.Name == model.Name && c.WithKey == model.WithKey)
            ?? throw new NotFoundException("This model cannot be chosen for this room.");

        if (anyway && !(mine.AiTest == ModelTestStatus.Failed && mine.NextAiModel == model.Name && mine.NextAiWithKey == model.WithKey && choice.IsHere))
        {
            throw new ConflictException("The model has to be tested first.");
        }

        if (anyway || (choice is { IsTested: true, IsHere: true }))
        {
            Use(mine, choice.IsTested ? null : model, passed: false);
            await rooms.SaveChangesAsync();
            return;
        }

        StartTest(mine, model);
        await rooms.SaveChangesAsync();
        queue.Add(new ModelJob(mine.Id));
    }

    public async Task KeepAsync(Guid teacherId, string slug)
    {
        var mine = await FindAsync(teacherId, slug);
        if (mine.AiTest == ModelTestStatus.Running) throw new ConflictException("Wait until the model is tested.");
        Forget(mine);
        await rooms.SaveChangesAsync();
    }

    public async Task ProcessAsync(ModelJob job, CancellationToken ct)
    {
        if (await rooms.GetInstalledByIdAsync(job.InstalledId) is not { Room: { } room, NextAiModel: { } name } mine) return;
        var model = new ChosenModel(name, mine.NextAiWithKey);

        // The teacher can remove the key, or go back to the server, while the room is tested.
        Task<bool> IsWantedAsync() => rooms.IsTestingAsync(mine.Id, model);
        if (!await IsWantedAsync()) return;

        async Task SayAsync(string text)
        {
            mine.AiTestText = text;
            await rooms.SaveChangesAsync();
        }

        var log = new StringBuilder();
        var problem = "The test was stopped.";
        try
        {
            if (!model.WithKey)
            {
                var installed = await ollama.GetAsync(ct) ?? throw new ConflictException("Ollama does not answer on this server.");
                if (!installed.Any(m => m.Is(name))) await models.DownloadAsync(name, SayAsync, ct);

                // The author tried this one already; it was only missing here.
                if (name == options.Value.AiModelOf(room))
                {
                    Use(mine, null, passed: true);
                    return;
                }
            }

            await SayAsync($"pwnlabs is solving the room with {name}.");
            if (await verifier.SolveWithAsync(room, model, mine.TeacherId, log, ct))
            {
                if (await IsWantedAsync()) Use(mine, model, passed: true);
                return;
            }

            problem = room.SolverImage is null
                ? $"This version of the room brings no solve.py, so pwnlabs cannot find out if it works with {name}."
                : $"The room could not be solved with {name}.";
        }
        catch (ConflictException ex)
        {
            // The page continues after it with a sentence of its own.
            problem = ex.Message.TrimEnd('.') + ".";
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            problem = $"The room could not be tested: {ex.Message.TrimEnd('.')}.";
        }
        finally
        {
            // Nothing is written over what the teacher chose in the meantime.
            if (mine.AiTest != ModelTestStatus.Running || await IsWantedAsync())
            {
                if (mine.AiTest == ModelTestStatus.Running)
                {
                    (mine.AiTest, mine.AiTestText) = (ModelTestStatus.Failed, problem);
                    mine.AiTestLog = Shorten(log.ToString());
                }

                await rooms.SaveChangesAsync();
            }
        }
    }

    public async Task FailInterruptedAsync()
    {
        foreach (var mine in await rooms.GetTestingModelAsync())
        {
            (mine.AiTest, mine.AiTestText) = (ModelTestStatus.Failed, "The server was restarted before the test was over.");
        }

        await rooms.SaveChangesAsync();
    }

    // What the author used, what the server has, and what the configuration offers, the smallest first. Then the key.
    private List<ModelChoice> ChoicesOf(InstalledRoom mine, string tested, List<InstalledModel> installed, TeacherAiKey? key, bool elsewhere)
    {
        // Nothing can be downloaded to another computer.
        var offered = elsewhere ? [] : options.Value.AiModels;
        var names = new[] { tested, mine.AiWithKey ? null : mine.AiModel, mine.NextAiWithKey ? null : mine.NextAiModel }.OfType<string>().Where(name => name != "")
            .Concat(offered.Select(m => m.Name)).Distinct().ToList();
        names.AddRange(installed.Where(m => m.CanChat && !names.Any(m.Is)).Select(m => m.Name));

        // A room keeps the model it had with the key until the new one solves it.
        var withKey = key is null ? [] : new[] { mine.AiWithKey ? mine.AiModel : null, key.Model }.OfType<string>().Distinct()
            .Select(name => new ModelChoice(name, false, IsHere: true, null, WithKey: true));

        return names.Select(name =>
        {
            var here = installed.FirstOrDefault(m => m.Is(name));
            return new ModelChoice(name, name == tested, here is not null, here?.SizeMb ?? offered.FirstOrDefault(m => m.Name == name)?.SizeMb);
        }).OrderBy(c => c.SizeMb ?? long.MaxValue).ThenBy(c => c.Name).Concat(withKey).ToList();
    }

    /// <param name="model">Null goes back to the model the room was tested with.</param>
    internal static void Use(InstalledRoom mine, ChosenModel? model, bool passed)
    {
        (mine.AiModel, mine.AiWithKey, mine.AiModelPassed) = (model?.Name, model?.WithKey ?? false, model is null ? null : passed);
        Forget(mine);
    }

    internal static void StartTest(InstalledRoom mine, ChosenModel model) => (mine.NextAiModel, mine.NextAiWithKey, mine.AiTest, mine.AiTestText, mine.AiTestLog) =
        (model.Name, model.WithKey, ModelTestStatus.Running, "Waiting for its turn.", null);

    internal static void Forget(InstalledRoom mine) => (mine.NextAiModel, mine.NextAiWithKey, mine.AiTest, mine.AiTestText, mine.AiTestLog) =
        (null, false, ModelTestStatus.None, null, null);

    private static string? Shorten(string log)
    {
        var text = log.Replace("\0", "").Trim();
        return text == "" ? null : text.Length > MaxLog ? "...\n" + text[^MaxLog..] : text;
    }

    private async Task<InstalledRoom> FindAsync(Guid teacherId, string slug) =>
        (await rooms.GetInstalledAsync(teacherId)).FirstOrDefault(i => i.Room!.Slug == slug && i.Room is { UsesAi: true, Image: not "" })
            ?? throw new NotFoundException("Room not found.");
}
