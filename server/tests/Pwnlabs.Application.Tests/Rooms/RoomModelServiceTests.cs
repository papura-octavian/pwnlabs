using System.Text;
using Microsoft.Extensions.Options;
using NSubstitute;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Rooms.Models;
using Pwnlabs.Application.Rooms.Teacher;
using Pwnlabs.Application.Server;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Tests.Rooms;

public class RoomModelServiceTests
{
    private readonly IRoomRepository _rooms = Substitute.For<IRoomRepository>();
    private readonly IAiModels _ollama = Substitute.For<IAiModels>();
    private readonly IRoomModels _models = Substitute.For<IRoomModels>();
    private readonly IRoomVerifier _verifier = Substitute.For<IRoomVerifier>();
    private readonly IRoomJobQueue _queue = Substitute.For<IRoomJobQueue>();
    private readonly IAiRepository _keys = Substitute.For<IAiRepository>();
    private readonly Guid _teacher = Guid.NewGuid();
    private readonly InstalledRoom _mine;
    private readonly RoomModelService _sut;

    public RoomModelServiceTests()
    {
        var room = new Room { Slug = "locks", Title = "Locks", Description = "d", Image = "i", UsesAi = true, AiModel = "tested:9b", SolverImage = "s" };
        _mine = new InstalledRoom { TeacherId = _teacher, RoomId = room.Id, Room = room };
        _rooms.GetInstalledAsync(_teacher).Returns([_mine]);
        _rooms.GetInstalledByIdAsync(_mine.Id).Returns(_mine);
        _rooms.IsTestingAsync(_mine.Id, Arg.Any<ChosenModel>()).Returns(true);
        GivenOnTheServer(("tested:9b", 6000), ("big:27b", 17_000));
        _sut = new RoomModelService(_rooms, _ollama, _models, _verifier, _queue, _keys, Options.Create(new LabOptions
        {
            AiBaseUrl = "http://ollama:11434", AiModel = "usual:9b", AiModels = [new() { Name = "weak:4b", SizeMb = 3000 }]
        }));
    }

    [Fact]
    public async Task Get_OffersTheTestedModelTheOnesHereAndTheOnesOfTheSettings()
    {
        _ollama.GetAsync(Arg.Any<CancellationToken>()).Returns([new("tested:9b", 6000), new("big:27b", 17_000), new("numbers", 300, CanChat: false)]);
        var answer = await _sut.GetAsync(_teacher, "locks", default);
        Assert.Equal(("tested:9b", null, true, null), (answer.Current, answer.Passed, answer.HasOllama, answer.Test));
        Assert.Equal([new("weak:4b", false, false, 3000), new("tested:9b", true, true, 6000), new("big:27b", false, true, 17_000)], answer.Choices);
    }

    [Fact]
    public async Task Get_ModelsOfAnotherComputer_OffersOnlyWhatIsThere()
    {
        _ollama.AreElsewhereAsync().Returns(true);
        Assert.Equal(["tested:9b", "big:27b"], (await _sut.GetAsync(_teacher, "locks", default)).Choices.Select(c => c.Name));
    }

    [Fact]
    public async Task Get_RoomOfAnotherTeacherOrWithoutAnAi_IsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.GetAsync(_teacher, "other", default));
        _mine.Room!.UsesAi = false;
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.GetAsync(_teacher, "locks", default));
    }

    [Fact]
    public async Task Change_ModelThatPasses_IsUsedOnlyAfterTheTest()
    {
        await _sut.ChangeAsync(_teacher, "locks", new ChosenModel("big:27b"), false, default);
        _queue.Received(1).Add(new ModelJob(_mine.Id));
        Assert.Equal((null, "big:27b", ModelTestStatus.Running), (_mine.AiModel, _mine.NextAiModel, _mine.AiTest));
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ChangeAsync(_teacher, "locks", new ChosenModel("tested:9b"), false, default));

        GivenTestResult(true);
        await RunAsync();
        Assert.Equal(("big:27b", true, null, ModelTestStatus.None), (_mine.AiModel, _mine.AiModelPassed, _mine.NextAiModel, _mine.AiTest));
        await _models.DidNotReceiveWithAnyArgs().DownloadAsync(default!, default!, default);
    }

    [Fact]
    public async Task Change_ModelThatFails_KeepsTheOldOneUntilTheTeacherDecides()
    {
        await _sut.ChangeAsync(_teacher, "locks", new ChosenModel("big:27b"), false, default);
        GivenTestResult(false);
        await RunAsync();
        Assert.Null(_mine.AiModel);
        var test = (await _sut.GetAsync(_teacher, "locks", default)).Test!;
        Assert.Equal(("big:27b", "Failed", "The room could not be solved with big:27b.", "said no"), (test.Model, test.Status, test.Text, test.Log));

        await _sut.ChangeAsync(_teacher, "locks", new ChosenModel("big:27b"), true, default);
        Assert.Equal(("big:27b", false, ModelTestStatus.None), (_mine.AiModel, _mine.AiModelPassed, _mine.AiTest));
    }

    [Fact]
    public async Task Keep_ForgetsTheFailedTest()
    {
        (_mine.NextAiModel, _mine.AiTest) = ("big:27b", ModelTestStatus.Failed);
        await _sut.KeepAsync(_teacher, "locks");
        Assert.Equal((null, null, ModelTestStatus.None), (_mine.AiModel, _mine.NextAiModel, _mine.AiTest));
    }

    [Fact]
    public async Task Anyway_OnlyAfterAFailedTestOfAModelThatIsHere()
    {
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ChangeAsync(_teacher, "locks", new ChosenModel("big:27b"), true, default));
        (_mine.NextAiModel, _mine.AiTest) = ("weak:4b", ModelTestStatus.Failed);
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ChangeAsync(_teacher, "locks", new ChosenModel("weak:4b"), true, default));
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.ChangeAsync(_teacher, "locks", new ChosenModel("unknown:70b"), false, default));
    }

    [Fact]
    public async Task Change_BackToTheTestedModel_NeedsNoTest()
    {
        (_mine.AiModel, _mine.AiModelPassed) = ("big:27b", false);
        await _sut.ChangeAsync(_teacher, "locks", new ChosenModel("tested:9b"), false, default);
        Assert.Equal((null, null), (_mine.AiModel, _mine.AiModelPassed));
        _queue.DidNotReceive().Add(Arg.Any<IRoomJob>());
    }

    [Fact]
    public async Task Change_ModelThatIsNotHere_IsDownloadedFirst()
    {
        _models.DownloadAsync("weak:4b", Arg.Any<Func<string, Task>>(), Arg.Any<CancellationToken>()).Returns(Task.FromException(new ConflictException("The disk is almost full")));
        await _sut.ChangeAsync(_teacher, "locks", new ChosenModel("weak:4b"), false, default);
        await RunAsync();
        Assert.Equal((ModelTestStatus.Failed, "The disk is almost full."), (_mine.AiTest, _mine.AiTestText));
        await _verifier.DidNotReceiveWithAnyArgs().SolveWithAsync(default!, default!, default, default!, default);

        // The tested one was removed from the server: it comes back and is not tested again.
        GivenOnTheServer();
        await _sut.ChangeAsync(_teacher, "locks", new ChosenModel("tested:9b"), false, default);
        await RunAsync();
        await _models.Received(1).DownloadAsync("tested:9b", Arg.Any<Func<string, Task>>(), Arg.Any<CancellationToken>());
        Assert.Equal((null, ModelTestStatus.None), (_mine.AiModel, _mine.AiTest));
    }

    [Fact]
    public async Task Key_IsAChoiceNextToTheModelsOfTheServer_AlsoWithoutOllama()
    {
        GivenKey("small");
        _ollama.GetAsync(Arg.Any<CancellationToken>()).Returns((List<InstalledModel>?)null);
        Assert.Contains(new ModelChoice("small", false, true, null, WithKey: true), (await _sut.GetAsync(_teacher, "locks", default)).Choices);

        await _sut.ChangeAsync(_teacher, "locks", new ChosenModel("small", WithKey: true), false, default);
        _verifier.SolveWithAsync(_mine.Room!, new ChosenModel("small", WithKey: true), _teacher, Arg.Any<StringBuilder>(), Arg.Any<CancellationToken>()).Returns(true);
        await RunAsync();
        Assert.Equal(("small", true, true, null, false), (_mine.AiModel, _mine.AiWithKey, _mine.AiModelPassed, _mine.NextAiModel, _mine.NextAiWithKey));

        // The teacher chose another model for the key; this room keeps its own until that one solves it.
        GivenKey("bigger");
        var answer = await _sut.GetAsync(_teacher, "locks", default);
        Assert.Equal(("small", true), (answer.Current, answer.WithKey));
        Assert.Equal(["small", "bigger"], answer.Choices.Where(c => c.WithKey).Select(c => c.Name));
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ChangeAsync(_teacher, "locks", new ChosenModel("tested:9b"), false, default));
    }

    [Fact]
    public async Task KeyRemovedDuringTheTest_ChangesNothing()
    {
        GivenKey("small");
        await _sut.ChangeAsync(_teacher, "locks", new ChosenModel("small", WithKey: true), false, default);
        _verifier.SolveWithAsync(default!, default!, default, default!, default).ReturnsForAnyArgs(_ =>
        {
            _rooms.IsTestingAsync(_mine.Id, Arg.Any<ChosenModel>()).Returns(false);
            _rooms.ClearReceivedCalls();
            return true;
        });
        await RunAsync();
        Assert.False(_mine.AiWithKey);
        await _rooms.DidNotReceive().SaveChangesAsync();
    }

    [Fact]
    public async Task Restart_FailsTheTestThatWasRunning()
    {
        (_mine.NextAiModel, _mine.AiTest) = ("big:27b", ModelTestStatus.Running);
        _rooms.GetTestingModelAsync().Returns([_mine]);
        await _sut.FailInterruptedAsync();
        Assert.Equal(ModelTestStatus.Failed, _mine.AiTest);
    }

    private Task RunAsync() => _sut.ProcessAsync(new ModelJob(_mine.Id), default);

    private void GivenTestResult(bool passed) => _verifier.SolveWithAsync(_mine.Room!, new ChosenModel("big:27b"), _teacher, Arg.Any<StringBuilder>(), Arg.Any<CancellationToken>())
        .Returns(call => { call.Arg<StringBuilder>().Append("said no"); return passed; });

    private void GivenKey(string model) => _keys.GetKeyAsync(_teacher)
        .Returns(new TeacherAiKey { TeacherId = _teacher, Address = "https://company.example/v1", LockedKey = "x", KeyEnding = "x", Model = model });

    private void GivenOnTheServer(params (string Name, long SizeMb)[] models) =>
        _ollama.GetAsync(Arg.Any<CancellationToken>()).Returns(models.Select(m => new InstalledModel(m.Name, m.SizeMb)).ToList());
}
