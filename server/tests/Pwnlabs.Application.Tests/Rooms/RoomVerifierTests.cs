using System.Text;
using Microsoft.Extensions.Options;
using NSubstitute;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Rooms.Teacher;
using Pwnlabs.Application.Tests.Ai;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Tests.Rooms;

public class RoomVerifierTests
{
    private readonly ILabOrchestrator _orchestrator = Substitute.For<ILabOrchestrator>();
    private readonly IRoomProbe _probe = Substitute.For<IRoomProbe>();
    private readonly IFlagGenerator _flags = Substitute.For<IFlagGenerator>();
    private readonly StringBuilder _log = new();
    private readonly LabOptions _options = new();
    private readonly RoomVerifier _sut;
    private readonly Guid _teacher = Guid.NewGuid();
    private int _generated;

    public RoomVerifierTests()
    {
        _flags.Generate().Returns(_ => $"pwnlabs{{{++_generated}}}");
        _orchestrator.StartLabAsync(Arg.Any<LabSpec>()).Returns(new StartedLab { ContainerId = "c", ContainerPort = 5000 });
        _probe.AnswersAsync(5000, Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns(true);
        _sut = new RoomVerifier(_orchestrator, _flags, _probe, AiParts.Routes(_options), Options.Create(new TeacherRoomOptions()));
    }

    [Fact]
    public async Task SolverPrintsTheFlagsOfBothCopies_IsVerified()
    {
        GivenSolverOutput("pwnlabs{1}", "found it: pwnlabs{2}");
        Assert.Equal((true, RoomVerification.Automatic), await VerifyAsync(CreateRoom("solver")));
        await _orchestrator.Received(2).StopLabAsync("c");
    }

    [Fact]
    public async Task FlagWrittenInTheCode_FailsOnTheSecondCopy()
    {
        GivenSolverOutput("pwnlabs{1}", "pwnlabs{1}");
        Assert.Equal((false, RoomVerification.NotTested), await VerifyAsync(CreateRoom("solver")));
        Assert.Contains("Copy 2: solve.py did not print these flags: main", _log.ToString());
        await _orchestrator.Received(2).StopLabAsync("c");
    }

    [Fact]
    public async Task RoomThatDoesNotAnswer_FailsWithItsOutput()
    {
        _probe.AnswersAsync(5000, Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns(false);
        _orchestrator.GetLogsAsync("c").Returns("Permission denied: /app/data.db");
        Assert.False((await VerifyAsync(CreateRoom(null))).Passed);
        Assert.Contains("Permission denied", _log.ToString());
        await _orchestrator.Received(1).StopLabAsync("c");
    }

    [Fact]
    public async Task NoSolver_PassesButStillHasToBeSolvedByHand() =>
        Assert.Equal((true, RoomVerification.NotTested), await VerifyAsync(CreateRoom(null)));

    [Fact]
    public async Task RoomOfTheStore_IsSolvedOnce()
    {
        GivenSolverOutput("pwnlabs{1}", "nothing");
        var room = CreateRoom("solver");
        room.OwnerId = null;
        Assert.Equal((true, RoomVerification.Automatic), await VerifyAsync(room));
        await _orchestrator.Received(1).StopLabAsync("c");
    }

    [Fact]
    public async Task DuelOfTheStore_StartsWithFlagsForBothPlayers()
    {
        var room = CreateRoom(null);
        (room.OwnerId, room.Players) = (null, 2);
        Assert.True((await VerifyAsync(room)).Passed);
        await _orchestrator.Received(1).StartLabAsync(Arg.Is<LabSpec>(s => s.Players == 2 && s.Flags.Keys.SequenceEqual(new[] { "p1_main", "p2_main" })));
    }

    [Fact]
    public async Task AiRoomOfTheStore_CanBeInstalledBeforeTheModel()
    {
        var room = CreateRoom(null);
        (room.OwnerId, room.UsesAi) = (null, true);
        Assert.True((await VerifyAsync(room)).Passed);
        await _orchestrator.DidNotReceive().StartLabAsync(Arg.Any<LabSpec>());
    }

    [Fact]
    public async Task AiRoomOfTheStore_IsNotSolvedWhenItIsInstalled()
    {
        var room = CreateAiRoom();
        Assert.True((await VerifyAsync(room)).Passed);
        await _orchestrator.DidNotReceiveWithAnyArgs().RunSolverAsync(default, default!, default, default, default);
        await _orchestrator.Received(1).StartLabAsync(Arg.Is<LabSpec>(s => s.Ai!.Model == "usual"));
    }

    [Fact]
    public async Task AnotherModel_GetsASecondTry()
    {
        GivenSolverOutput("no", "pwnlabs{2}");
        Assert.True(await _sut.SolveWithAsync(CreateAiRoom(), new ChosenModel("weak"), _teacher, _log, default));
        await _orchestrator.Received(2).StartLabAsync(Arg.Is<LabSpec>(s => s.Ai!.Model == "weak"));

        GivenSolverOutput("no", "no");
        Assert.False(await _sut.SolveWithAsync(CreateAiRoom(), new ChosenModel("weak"), _teacher, _log, default));
        var untested = CreateAiRoom();
        untested.SolverImage = null;
        Assert.False(await _sut.SolveWithAsync(untested, new ChosenModel("weak"), _teacher, _log, default));
    }

    [Fact]
    public async Task AnotherModelInADuel_OnePlayerHasTheFlag()
    {
        GivenSolverOutput("pwnlabs{2}", "");
        var room = CreateAiRoom();
        room.Players = 2;
        Assert.True(await _sut.SolveWithAsync(room, new ChosenModel("weak"), _teacher, _log, default));
    }

    private Room CreateAiRoom()
    {
        (_options.AiBaseUrl, _options.AiModel) = ("http://ollama:11434", "usual");
        var room = CreateRoom("solver");
        (room.OwnerId, room.UsesAi) = (null, true);
        return room;
    }

    private Task<(bool Passed, RoomVerification Verification)> VerifyAsync(Room room) => _sut.VerifyAsync(room, _log, CancellationToken.None);

    private void GivenSolverOutput(string first, string second) =>
        _orchestrator.RunSolverAsync(Arg.Any<Guid>(), "solver", 80, Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns(first, second);

    private static Room CreateRoom(string? solver)
    {
        var room = new Room { Slug = "r", OwnerId = Guid.NewGuid(), Title = "R", Description = "d", Image = "i", ContainerPort = 80, SolverImage = solver };
        room.Flags.Add(new RoomFlag { RoomId = room.Id, Key = "main", Title = "Main", Hint = "h" });
        return room;
    }
}
