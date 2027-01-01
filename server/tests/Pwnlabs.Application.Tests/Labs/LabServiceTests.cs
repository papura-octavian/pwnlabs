using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ReceivedExtensions;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Labs.Dtos;
using Pwnlabs.Application.Server;
using Pwnlabs.Application.Tests.Ai;
using Pwnlabs.Application.Tests.Server;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Tests.Labs;

public class LabServiceTests
{
    private readonly ILabRepository _labRepository = Substitute.For<ILabRepository>();
    private readonly ILabOrchestrator _orchestrator = Substitute.For<ILabOrchestrator>();
    private readonly IRoomRepository _roomRepository = Substitute.For<IRoomRepository>();
    private readonly IFlagGenerator _flagGenerator = Substitute.For<IFlagGenerator>();
    private readonly ISolveRepository _solveRepository = Substitute.For<ISolveRepository>();
    private readonly ILabGateway _gateway = Substitute.For<ILabGateway>();
    private readonly ISessionRepository _sessions = Substitute.For<ISessionRepository>();
    private readonly ISessionNotifier _notifier = Substitute.For<ISessionNotifier>();
    private readonly IServerCapacity _capacity = Capacity.Of(labs: 10);
    private readonly IDesktopService _desktops = Substitute.For<IDesktopService>();
    private readonly LabService _sut;

    private readonly Guid _userId = Guid.NewGuid();
    

    public LabServiceTests()
    {
        var options = Options.Create(new LabOptions
        {
            LifetimeMinutes = 60,
        });

        _labRepository.GetActiveByUserAsync(Arg.Any<Guid>()).Returns(new List<LabInstance>());
        _gateway.Open(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<int>()).Returns(call => call.ArgAt<int>(2));

        _sut = new LabService(_labRepository, _orchestrator, _roomRepository, options, _flagGenerator, _solveRepository, new LabStartGate(), new DuelQueue(), _desktops, _gateway, _sessions, _notifier, _capacity, AiParts.Routes(options.Value), NullLogger<LabService>.Instance);
    }

    // ---------- Duels ----------

    [Fact]
    public async Task JoinDuel_TwoClassmates_ShareOneContainerWithTheirOwnFlags()
    {
        var (session, first, second) = GivenDuel();
        LabSpec? spec = null;
        _orchestrator.StartLabAsync(Arg.Do<LabSpec>(s => spec = s)).Returns(new StartedLab { ContainerId = "duel", ContainerPort = 1, RivalPort = 2 });
        var saved = new List<LabInstance>();
        _labRepository.Add(Arg.Do<LabInstance>(saved.Add));

        Assert.Null(await _sut.JoinDuelAsync(first, "duel", session.Id));
        Assert.NotNull(await _sut.JoinDuelAsync(second, "duel", session.Id));

        Assert.Equal([(first, 1), (second, 2)], saved.Select(l => (l.UserId, l.ContainerPort)));
        Assert.All(saved, l => Assert.Equal("duel", l.ContainerId));
        Assert.Equal(["p1_win", "p2_win"], spec!.Flags.Keys);
        Assert.NotEqual(saved[0].Flags[0].FlagHash, saved[1].Flags[0].FlagHash);
        Assert.Equal("Ana", spec.Settings!["PWNLABS_PLAYER_1"]);
    }

    [Fact]
    public async Task JoinDuel_AskingAgainAlone_KeepsWaiting()
    {
        var (session, first, _) = GivenDuel();
        Assert.Null(await _sut.JoinDuelAsync(first, "duel", session.Id));
        Assert.Null(await _sut.JoinDuelAsync(first, "duel", session.Id));
        await _orchestrator.DidNotReceive().StartLabAsync(Arg.Any<LabSpec>());
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public async Task Stop_Duel_ContainersGoWithTheLastPlayer(bool rivalStillPlays, int stops)
    {
        var lab = new LabInstance { UserId = _userId, ContainerId = "duel", Image = "i", RoomId = Guid.NewGuid(), Room = CreateDuelRoom(), ExpiresAt = DateTime.UtcNow.AddHours(1), LifetimeEndsAt = DateTime.UtcNow.AddHours(1) };
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);
        _labRepository.AnyOtherRunningAsync("duel", lab.Id).Returns(rivalStillPlays);

        await _sut.StopAsync(_userId, lab.Id);

        Assert.Equal(LabStatus.Stopped, lab.Status);
        _gateway.Received(1).Close(lab.Id);
        await _orchestrator.Received(stops).StopLabAsync("duel");
    }

    private (Session Session, Guid First, Guid Second) GivenDuel()
    {
        var number = 0;
        _flagGenerator.Generate().Returns(_ => $"flag{++number}");
        _flagGenerator.Hash(Arg.Any<string>()).Returns(call => call.Arg<string>());

        var group = new Group { TeacherId = Guid.NewGuid(), Name = "g", ClassCode = "K7X-9QM" };
        foreach (var name in new[] { "Ana", "Ion" })
        {
            group.Students.Add(new User { Username = name, NormalizedUsername = name, FullName = name, PasswordHash = "h", Role = UserRole.Student });
        }

        var room = CreateDuelRoom();
        var session = new Session
        {
            GroupId = group.Id, Group = group, Name = "s", DurationMinutes = 50, Status = SessionStatus.Open, EndsAt = DateTime.UtcNow.AddMinutes(50)
        };
        session.Rooms.Add(new SessionRoom { SessionId = session.Id, RoomId = room.Id, Room = room });
        _sessions.GetForStudentAsync(Arg.Any<Guid>(), session.Id).Returns(session);
        return (session, group.Students[0].Id, group.Students[1].Id);
    }

    private static Room CreateDuelRoom()
    {
        var room = new Room { Slug = "duel", Title = "Duel", Description = "d", Image = "i", ContainerPort = 8360, Players = 2, IsPublished = true };
        room.Flags.Add(new RoomFlag { RoomId = room.Id, Key = "win", Title = "Win", Hint = "h" });
        return room;
    }

    // ---------- StartAsync ----------

    [Fact]
    public async Task StartAsync_SecondStartWhileTheFirstIsStillStarting_ThrowsConflict()
    {
        // The first container is still starting, so its lab is not in the database yet.
        var container = new TaskCompletionSource<StartedLab>();
        _roomRepository.GetPublishedBySlugAsync("nginx-welcome", Arg.Any<Guid?>()).Returns(CreateRoom());
        _orchestrator.StartLabAsync(Arg.Any<LabSpec>()).Returns(container.Task);

        var first = _sut.StartAsync(_userId, "nginx-welcome");
        await Assert.ThrowsAsync<ConflictException>(() => _sut.StartAsync(_userId, "nginx-welcome"));

        container.SetResult(new StartedLab { ContainerId = "container-123", ContainerPort = 55012 });
        await first;
        await _orchestrator.Received(1).StartLabAsync(Arg.Any<LabSpec>());
    }

    [Fact]
    public async Task StartAsync_ManyUsersAtOnce_NeverMoreThanTheServerLimit()
    {
        var container = new TaskCompletionSource<StartedLab>();
        _roomRepository.GetPublishedBySlugAsync("nginx-welcome", Arg.Any<Guid?>()).Returns(CreateRoom());
        _orchestrator.StartLabAsync(Arg.Any<LabSpec>()).Returns(container.Task);

        var starts = Enumerable.Range(0, 30).Select(_ => _sut.StartAsync(Guid.NewGuid(), "nginx-welcome")).ToList();
        container.SetResult(new StartedLab { ContainerId = "container-123", ContainerPort = 55012 });
        await Task.WhenAll(starts.Select(s => s.ContinueWith(_ => { }, TaskScheduler.Default)));

        Assert.Equal(10, starts.Count(s => s.IsCompletedSuccessfully));
        Assert.All(starts.Where(s => s.IsFaulted), s => Assert.IsType<ConflictException>(s.Exception!.InnerException));
    }

    [Fact]
    public async Task StartAsync_ContainerFailsToStart_FreesItsPlace()
    {
        _roomRepository.GetPublishedBySlugAsync("nginx-welcome", Arg.Any<Guid?>()).Returns(CreateRoom());
        _orchestrator.StartLabAsync(Arg.Any<LabSpec>()).Returns(
            _ => throw new InvalidOperationException("no image"),
            _ => Task.FromResult(new StartedLab { ContainerId = "container-123", ContainerPort = 55012 }));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.StartAsync(_userId, "nginx-welcome"));

        Assert.NotNull(await _sut.StartAsync(_userId, "nginx-welcome"));
    }

    [Fact]
    public async Task StartAsync_LabCannotBeSaved_StopsTheContainer()
    {
        _roomRepository.GetPublishedBySlugAsync("nginx-welcome", Arg.Any<Guid?>()).Returns(CreateRoom());
        _orchestrator.StartLabAsync(Arg.Any<LabSpec>()).Returns(new StartedLab { ContainerId = "container-123", ContainerPort = 55012 });
        _labRepository.SaveChangesAsync().Returns(Task.FromException(new InvalidOperationException("database is down")));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.StartAsync(_userId, "nginx-welcome"));

        await _orchestrator.Received(1).StopLabAsync("container-123");
    }

    [Fact]
    public async Task StartAsync_NoActiveLabs_StartsContainerAndSavesLab()
    {
        // Arrange
        _labRepository.CountActiveByUserAsync(_userId).Returns(0);
        _roomRepository.GetPublishedBySlugAsync("nginx-welcome", Arg.Any<Guid?>()).Returns(CreateRoom());
        _orchestrator.StartLabAsync(Arg.Any<LabSpec>())
            .Returns(new StartedLab
            {
                ContainerId = "container-123",
                ContainerPort = 55012
            });

        // Act
        var before = DateTime.UtcNow;
        var result = await _sut.StartAsync(_userId, "nginx-welcome");
        var after = DateTime.UtcNow;

        // Assert
        await _orchestrator.Received(1).StartLabAsync(Arg.Is<LabSpec>(s => s.Image == "nginx:alpine" && s.UserId == _userId));

        _labRepository.Received(1).Add(Arg.Is<LabInstance>(l =>
            l.UserId == _userId &&
            l.ContainerId == "container-123" &&
            l.HostPort == 55012));

        await _labRepository.Received(1).SaveChangesAsync();

        Assert.Equal("http://127.0.0.1:55012", result.Url);
        Assert.InRange(result.ExpiresAt, before.AddMinutes(60), after.AddMinutes(60));
    }

    [Fact]
    public async Task StartAsync_PublicHostConfigured_UrlUsesThatHost()
    {
        // Arrange: a lab reached from a VM on the host-only network.
        var options = Options.Create(new LabOptions
        {
            LifetimeMinutes = 60,
            PublicHost = "192.168.56.1",
        });
        var sut = new LabService(_labRepository, _orchestrator, _roomRepository, options, _flagGenerator, _solveRepository, new LabStartGate(), new DuelQueue(), _desktops, _gateway, _sessions, _notifier, _capacity, AiParts.Routes(options.Value), NullLogger<LabService>.Instance);
        _labRepository.CountActiveByUserAsync(_userId).Returns(0);
        _roomRepository.GetPublishedBySlugAsync("nginx-welcome", Arg.Any<Guid?>()).Returns(CreateRoom());
        _orchestrator.StartLabAsync(Arg.Any<LabSpec>())
            .Returns(new StartedLab { ContainerId = "container-123", ContainerPort = 20007 });

        // Act
        var result = await sut.StartAsync(_userId, "nginx-welcome");

        // Assert
        Assert.Equal("http://192.168.56.1:20007", result.Url);
    }

    [Fact]
    public async Task StartAsync_KnownRoom_StartsContainerWithRoomImageAndPort()
    {
        // Arrange
        var userId = Guid.CreateVersion7();

        var room = CreateRoom("custom-room");
        room.Image = "pwnlabs/test-room:1";
        room.ContainerPort = 8080;

        _roomRepository.GetPublishedBySlugAsync("custom-room", Arg.Any<Guid?>()).Returns(room);

        _orchestrator
            .StartLabAsync(Arg.Any<LabSpec>())
            .Returns(new StartedLab { ContainerId = "container-123", ContainerPort = 49152 });

        // Act
        await _sut.StartAsync(userId, "custom-room");

        // Assert
        await _orchestrator.Received(1)
            .StartLabAsync(Arg.Is<LabSpec>(s =>
                s.Image == "pwnlabs/test-room:1" && s.ContainerPort == 8080 && s.UserId == userId));

        _labRepository.Received(1).Add(Arg.Is<LabInstance>(l =>
            l.RoomId == room.Id &&
            l.Image == "pwnlabs/test-room:1"));
    }

    [Fact]
    public async Task StartAsync_ReturnsRoomSlugAndTitle()
    {
        // Arrange
        _labRepository.CountActiveByUserAsync(_userId).Returns(0);
        _roomRepository.GetPublishedBySlugAsync("nginx-welcome", Arg.Any<Guid?>()).Returns(CreateRoom());
        _orchestrator.StartLabAsync(Arg.Any<LabSpec>())
            .Returns(new StartedLab
            {
                ContainerId = "container-123",
                ContainerPort = 55012
            });

        // Act
        var result = await _sut.StartAsync(_userId, "nginx-welcome");

        // Assert
        Assert.Equal("nginx-welcome", result.RoomSlug);
        Assert.Equal("Nginx Welcome", result.RoomTitle);
    }

    [Fact]
    public async Task StartAsync_UnknownRoom_ThrowsNotFoundAndDoesNotStartContainer()
    {
        // Arrange 
        var userId = Guid.CreateVersion7();
        _roomRepository.GetPublishedBySlugAsync("does-not-exist", Arg.Any<Guid?>()).Returns((Room?)null);

        // Act + Assert
        await Assert.ThrowsAsync<NotFoundException>(
            () => _sut.StartAsync(userId, "does-not-exist"));

        await _orchestrator.DidNotReceive()
            .StartLabAsync(Arg.Any<LabSpec>());
        _labRepository.DidNotReceive().Add(Arg.Any<LabInstance>());
    }

    [Fact]
    public async Task StartAsync_ActiveLabExists_ThrowsConflictException()
    {
        // Arrange
        _labRepository.CountActiveByUserAsync(_userId).Returns(1);

        // Act + Assert
        await Assert.ThrowsAsync<ConflictException>(() => _sut.StartAsync(_userId, "nginx-welcome"));
        await _orchestrator.DidNotReceive().StartLabAsync(Arg.Any<LabSpec>());
    }

    [Fact]
    public async Task StartAsync_LimitReached_MessageContainsConfiguredLimit()
    {
        // Arrange
        var options = Options.Create(new LabOptions
        {
            LifetimeMinutes = 60,
        });
        var sut = new LabService(_labRepository, _orchestrator, _roomRepository, options, _flagGenerator, _solveRepository, new LabStartGate(), new DuelQueue(), _desktops, _gateway, _sessions, _notifier, Capacity.Of(labsEach: 3), AiParts.Routes(options.Value), NullLogger<LabService>.Instance);

        _labRepository.CountActiveByUserAsync(_userId).Returns(3);   // user is AT the limit

        // Act
        var ex = await Assert.ThrowsAsync<ConflictException>(() => 
            sut.StartAsync(_userId, "nginx-welcome")
        );

        // Assert
        Assert.Contains("You already have 3 labs open. Stop one of them to start a new one.", ex.Message);
    }

    [Fact]
    public async Task StartAsync_LimitOfOne_MessageUsesSingular()
    {
        // Arrange
        var options = Options.Create(new LabOptions
        {
            LifetimeMinutes = 60,
        });
        var sut = new LabService(_labRepository, _orchestrator, _roomRepository, options, _flagGenerator, _solveRepository, new LabStartGate(), new DuelQueue(), _desktops, _gateway, _sessions, _notifier, _capacity, AiParts.Routes(options.Value), NullLogger<LabService>.Instance);

        _labRepository.CountActiveByUserAsync(_userId).Returns(1);   // user is AT the limit

        // Act
        var ex = await Assert.ThrowsAsync<ConflictException>(() => 
            sut.StartAsync(_userId, "nginx-welcome")
        );

        // Assert
        Assert.Contains("You already have an active lab. Stop it before starting a new one.", ex.Message);
    }

    [Fact]
    public async Task StartAsync_ActiveLabForSameRoom_ThrowsConflictAndDoesNotStartContainer()
    {
        // Arrange
        var options = Options.Create(new LabOptions
        {
            LifetimeMinutes = 60,
        });
        var sut = new LabService(_labRepository, _orchestrator, _roomRepository, options, _flagGenerator, _solveRepository, new LabStartGate(), new DuelQueue(), _desktops, _gateway, _sessions, _notifier, Capacity.Of(labsEach: 3), AiParts.Routes(options.Value), NullLogger<LabService>.Instance);

        var room = CreateRoom();
        var existingLab = CreateLab(_userId);
        existingLab.RoomId = room.Id;

        _labRepository.CountActiveByUserAsync(_userId).Returns(1);
        _labRepository.GetActiveByUserAsync(_userId).Returns(new List<LabInstance> { existingLab });
        _roomRepository.GetPublishedBySlugAsync("nginx-welcome", Arg.Any<Guid?>()).Returns(room);
        _orchestrator.StartLabAsync(Arg.Any<LabSpec>())
            .Returns(new StartedLab { ContainerId = "container-456", ContainerPort = 55013 });

        // Act
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            sut.StartAsync(_userId, "nginx-welcome")
        );

        // Assert
        Assert.Contains("same lab", ex.Message);
        await _orchestrator.DidNotReceive().StartLabAsync(Arg.Any<LabSpec>());
    }

    [Fact]
    public async Task StartAsync_ActiveLabForOtherRoom_StartsContainer()
    {
        // Arrange
        var options = Options.Create(new LabOptions
        {
            LifetimeMinutes = 60,
        });
        var sut = new LabService(_labRepository, _orchestrator, _roomRepository, options, _flagGenerator, _solveRepository, new LabStartGate(), new DuelQueue(), _desktops, _gateway, _sessions, _notifier, Capacity.Of(labsEach: 3), AiParts.Routes(options.Value), NullLogger<LabService>.Instance);

        var room = CreateRoom();
        var existingLab = CreateLab(_userId);

        _labRepository.CountActiveByUserAsync(_userId).Returns(1);
        _labRepository.GetActiveByUserAsync(_userId).Returns(new List<LabInstance> { existingLab });
        _roomRepository.GetPublishedBySlugAsync("nginx-welcome", Arg.Any<Guid?>()).Returns(room);
        _orchestrator.StartLabAsync(Arg.Any<LabSpec>())
            .Returns(new StartedLab { ContainerId = "container-456", ContainerPort = 55013 });

        // Act
        await sut.StartAsync(_userId, "nginx-welcome");

        // Assert
        await _orchestrator.Received(1).StartLabAsync(Arg.Any<LabSpec>());
    }

    [Fact]
    public async Task StartAsync_GlobalLimitReached_ThrowsConflictAndDoesNotStartContainer()
    {
        // Arrange
        var room = CreateRoom();

        _labRepository.CountActiveByUserAsync(_userId).Returns(0);   // user is under his own limit
        _labRepository.CountAllRunningAsync().Returns(10);           // host is AT MaxActiveLabsTotal
        _roomRepository.GetPublishedBySlugAsync("nginx-welcome", Arg.Any<Guid?>()).Returns(room);
        _orchestrator.StartLabAsync(Arg.Any<LabSpec>())
            .Returns(new StartedLab { ContainerId = "container-789", ContainerPort = 55014 });

        // Act
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            _sut.StartAsync(_userId, "nginx-welcome")
        );

        // Assert
        Assert.Contains("full capacity", ex.Message);
        await _orchestrator.DidNotReceive().StartLabAsync(Arg.Any<LabSpec>());
    }

    [Theory]
    [InlineData(4940, true)]
    [InlineData(4941, false)]
    public async Task StartAsync_StartsOnlyWhatFitsInTheMemory(long usedMb, bool starts)
    {
        var room = CreateRoom();
        room.UsualMemoryMb = 60;
        _capacity.GetLimitsAsync().Returns(new ServerLimits(8000, 5000, 100, 10, 0));
        _capacity.GetUseAsync().Returns(new ServerUse(4, 2, usedMb));
        _roomRepository.GetPublishedBySlugAsync("nginx-welcome", Arg.Any<Guid?>()).Returns(room);
        _orchestrator.StartLabAsync(Arg.Any<LabSpec>()).Returns(new StartedLab { ContainerId = "c", ContainerPort = 55015 });

        if (starts) await _sut.StartAsync(_userId, "nginx-welcome");
        else await Assert.ThrowsAsync<ConflictException>(() => _sut.StartAsync(_userId, "nginx-welcome"));

        await _orchestrator.Received(starts ? 1 : 0).StartLabAsync(Arg.Any<LabSpec>());
    }

    [Fact]
    public async Task StartAsync_GlobalLimitExceeded_ThrowsConflictAndDoesNotStartContainer()
    {
        // Arrange
        var room = CreateRoom();

        _labRepository.CountActiveByUserAsync(_userId).Returns(0);   // user is under his own limit
        _labRepository.CountAllRunningAsync().Returns(11);           // host is ABOVE the limit (10)
        _roomRepository.GetPublishedBySlugAsync("nginx-welcome", Arg.Any<Guid?>()).Returns(room);
        _orchestrator.StartLabAsync(Arg.Any<LabSpec>())
            .Returns(new StartedLab { ContainerId = "container-790", ContainerPort = 55015 });

        // Act
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            _sut.StartAsync(_userId, "nginx-welcome")
        );

        // Assert
        Assert.Contains("full capacity", ex.Message);
        await _orchestrator.DidNotReceive().StartLabAsync(Arg.Any<LabSpec>());
    }

    [Fact]
    public async Task StartAsync_GeneratesOneFlagPerRoomFlag_AndPassesThemByKey()
    {
        // Arrange
        var room = CreateRoomWithFlags("history", "server", "premium");
        _roomRepository.GetPublishedBySlugAsync(room.Slug, Arg.Any<Guid?>()).Returns(room);
        _flagGenerator.Generate().Returns("pwnlabs{one}", "pwnlabs{two}", "pwnlabs{three}");
        _orchestrator.StartLabAsync(Arg.Any<LabSpec>())
            .Returns(new StartedLab { ContainerId = "container-123", ContainerPort = 55012 });

        // Act
        await _sut.StartAsync(_userId, room.Slug);

        // Assert
        _flagGenerator.Received(3).Generate();
        await _orchestrator.Received(1).StartLabAsync(
            Arg.Is<LabSpec>(spec =>
                spec.Flags.Count == 3
                && spec.Flags["history"] == "pwnlabs{one}"
                && spec.Flags["server"] == "pwnlabs{two}"
                && spec.Flags["premium"] == "pwnlabs{three}"));
    }

    [Fact]
    public async Task StartAsync_RoomWithCompanions_PassesThemToTheOrchestrator()
    {
        // Arrange
        var room = CreateRoom();
        room.Companions = [new RoomCompanion { Name = "target", Image = "pwnlabs/code-runner:latest" }];
        _roomRepository.GetPublishedBySlugAsync(room.Slug, Arg.Any<Guid?>()).Returns(room);
        _orchestrator.StartLabAsync(Arg.Any<LabSpec>())
            .Returns(new StartedLab { ContainerId = "container-123", ContainerPort = 55012 });

        // Act
        await _sut.StartAsync(_userId, room.Slug);

        // Assert
        await _orchestrator.Received(1).StartLabAsync(Arg.Is<LabSpec>(s =>
            s.Companions.Single() == new LabCompanion("target", "pwnlabs/code-runner:latest")));
    }

    [Theory]
    [InlineData(null, "small-model")]
    [InlineData("big-model", "big-model")]
    public async Task StartAsync_AiRoom_PassesItsModelOrTheConfiguredOne(string? model, string expected)
    {
        // Arrange
        var options = Options.Create(new LabOptions
        {
            LifetimeMinutes = 60,
            AiBaseUrl = "http://ollama:11434",
            AiModel = "small-model",
        });
        var sut = new LabService(_labRepository, _orchestrator, _roomRepository, options, _flagGenerator, _solveRepository, new LabStartGate(), new DuelQueue(), _desktops, _gateway, _sessions, _notifier, _capacity, AiParts.Routes(options.Value), NullLogger<LabService>.Instance);
        var room = CreateRoom();
        (room.UsesAi, room.AiModel) = (true, model);
        _roomRepository.GetPublishedBySlugAsync(room.Slug, Arg.Any<Guid?>()).Returns(room);
        _orchestrator.StartLabAsync(Arg.Any<LabSpec>())
            .Returns(new StartedLab { ContainerId = "container-123", ContainerPort = 55012 });

        // Act
        await sut.StartAsync(_userId, room.Slug);

        // Assert
        await _orchestrator.Received(1).StartLabAsync(Arg.Is<LabSpec>(s =>
            s.Ai == new LabAi("http://ollama:11434", expected)));
    }

    [Fact]
    public async Task StartAsync_InASession_UsesTheModelItsTeacherChose()
    {
        var options = Options.Create(new LabOptions { LifetimeMinutes = 60, AiBaseUrl = "http://ollama:11434", AiModel = "usual" });
        var sut = new LabService(_labRepository, _orchestrator, _roomRepository, options, _flagGenerator, _solveRepository, new LabStartGate(), new DuelQueue(), _desktops, _gateway, _sessions, _notifier, _capacity, AiParts.Routes(options.Value), NullLogger<LabService>.Instance);
        var (session, student, _) = GivenDuel();
        var room = session.Rooms[0].Room!;
        (room.Players, room.UsesAi) = (1, true);
        _roomRepository.GetChosenModelAsync(session.Group!.TeacherId, room).Returns(new ChosenModel("chosen"));
        _orchestrator.StartLabAsync(Arg.Any<LabSpec>()).Returns(new StartedLab { ContainerId = "c", ContainerPort = 1 });

        await sut.StartAsync(student, room.Slug, session.Id);

        await _orchestrator.Received(1).StartLabAsync(Arg.Is<LabSpec>(s => s.Ai!.Model == "chosen"));
    }

    [Fact]
    public async Task StartAsync_WithTheKeyOfTheTeacher_TheAnswersCountForTheStudent()
    {
        var (session, student, _) = GivenDuel();
        var room = session.Rooms[0].Room!;
        (room.Players, room.UsesAi) = (1, true);
        _roomRepository.GetChosenModelAsync(session.Group!.TeacherId, room).Returns(new ChosenModel("small", WithKey: true));
        LabSpec? spec = null;
        _orchestrator.StartLabAsync(Arg.Do<LabSpec>(s => spec = s)).Returns(new StartedLab { ContainerId = "c", ContainerPort = 1 });

        await _sut.StartAsync(student, room.Slug, session.Id);

        var ticket = AiParts.TicketOf(spec!.Ai!.BaseUrl);
        Assert.Equal((session.Group.TeacherId, student, session.Id), (ticket.TeacherId, ticket.Players.Single(), ticket.SessionId));
    }

    [Fact]
    public async Task StartAsync_AiRoomWithoutConfiguredModel_ThrowsConflict()
    {
        // Arrange: the default options of these tests have no AI model.
        var room = CreateRoom();
        room.UsesAi = true;
        _roomRepository.GetPublishedBySlugAsync(room.Slug, Arg.Any<Guid?>()).Returns(room);

        // Act + Assert
        await Assert.ThrowsAsync<ConflictException>(() => _sut.StartAsync(_userId, room.Slug));
        await _orchestrator.DidNotReceive().StartLabAsync(Arg.Any<LabSpec>());
    }

    [Fact]
    public async Task ReconcileAsync_MainContainerGone_RemovesItsCompanion()
    {
        // Arrange: only the companion of a "running" lab is still there.
        var lab = CreateLab(_userId);
        _labRepository.GetAllRunningAsync().Returns(new List<LabInstance> { lab });
        _orchestrator.ListManagedContainersAsync().Returns(new List<ManagedContainer>
        {
            new() { ContainerId = "companion-1", LabId = lab.Id }
        });

        // Act
        await _sut.ReconcileAsync();

        // Assert
        Assert.Equal(LabStatus.Failed, lab.Status);
        await _orchestrator.Received(1).StopLabAsync("companion-1");
    }

    [Fact]
    public async Task StartAsync_SavesOnlyTheHashOfEachFlag_OnTheLab()
    {
        // Arrange
        var room = CreateRoomWithFlags("history", "server");
        _roomRepository.GetPublishedBySlugAsync(room.Slug, Arg.Any<Guid?>()).Returns(room);
        _flagGenerator.Generate().Returns("pwnlabs{one}", "pwnlabs{two}");
        _flagGenerator.Hash("pwnlabs{one}").Returns("hash-one");
        _flagGenerator.Hash("pwnlabs{two}").Returns("hash-two");
        _orchestrator.StartLabAsync(Arg.Any<LabSpec>())
            .Returns(new StartedLab { ContainerId = "container-123", ContainerPort = 55012 });

        // Act
        await _sut.StartAsync(_userId, room.Slug);

        // Assert
        _labRepository.Received(1).Add(Arg.Is<LabInstance>(l =>
            l.Flags.Count == 2
            && l.Flags.All(f => f.LabInstanceId == l.Id)
            && l.Flags.Single(f => f.RoomFlagId == room.Flags[0].Id).FlagHash == "hash-one"
            && l.Flags.Single(f => f.RoomFlagId == room.Flags[1].Id).FlagHash == "hash-two"));
    }

    [Fact]
    public async Task StartAsync_RoomWithoutFlags_ThrowsAndDoesNotStartContainer()
    {
        // Arrange
        var room = CreateRoom();
        room.Flags = [];
        _roomRepository.GetPublishedBySlugAsync(room.Slug, Arg.Any<Guid?>()).Returns(room);

        // Act + Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.StartAsync(_userId, room.Slug));
        await _orchestrator.DidNotReceive().StartLabAsync(Arg.Any<LabSpec>());
    }

    // ---------- GetMyLabsAsync ----------

    [Fact]
    public async Task GetMyLabsAsync_ReturnsActiveLabsOfUser()
    {
        // Arrange
        var labs = new List<LabInstance> { CreateLab(_userId), CreateLab(_userId) };
        _labRepository.GetActiveByUserAsync(_userId).Returns(labs);
        _solveRepository.GetCapturedFlagIdsAsync(_userId, Arg.Any<Guid>()).Returns([]);

        // Act
        var result = await _sut.GetMyLabsAsync(_userId);

        // Assert
        Assert.Equal(2, result.Count);
        Assert.All(result, r => Assert.Equal("http://127.0.0.1:55012", r.Url));
    }

    [Fact]
    public async Task GetMyLabsAsync_TellsTheProgressInTheRoom()
    {
        var lab = CreateLabWithFlags(_userId, ("user", "aa"), ("root", "bb"));
        _labRepository.GetActiveByUserAsync(_userId).Returns([lab]);
        GivenCaptured(lab, "root");

        var result = Assert.Single(await _sut.GetMyLabsAsync(_userId));

        Assert.Equal((1, 2), (result.FoundFlags, result.TotalFlags));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetMyLabsAsync_OutsideASession_HasKaliWhenTheServerOffersIt(bool offered)
    {
        _labRepository.GetActiveByUserAsync(_userId).Returns([CreateLab(_userId)]);
        _solveRepository.GetCapturedFlagIdsAsync(_userId, Arg.Any<Guid>()).Returns([]);
        _desktops.IsOfferedAsync().Returns(offered);

        Assert.Equal(offered, Assert.Single(await _sut.GetMyLabsAsync(_userId)).HasDesktop);
    }

    // ---------- StopAsync ----------

    [Fact]
    public async Task StopAsync_OwnRunningLab_StopsContainerAndMarksStopped()
    {
        // Arrange
        var lab = CreateLab(ownerId: _userId);
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);

        // Act
        await _sut.StopAsync(_userId, lab.Id);

        // Assert
        await _orchestrator.Received(1).StopLabAsync("container-123");
        Assert.Equal(LabStatus.Stopped, lab.Status);
        Assert.NotNull(lab.StoppedAt);
        await _labRepository.Received(1).SaveChangesAsync();
    }

    [Fact]
    public async Task StopAsync_DoesNotWaitForDocker()
    {
        var lab = CreateLab(ownerId: _userId);
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);
        _orchestrator.StopLabAsync("container-123").Returns(new TaskCompletionSource().Task);

        await _sut.StopAsync(_userId, lab.Id).WaitAsync(TimeSpan.FromSeconds(5));

        _gateway.Received(1).Close(lab.Id);
        await _labRepository.Received(1).SaveChangesAsync();
    }

    [Fact]
    public async Task StopAsync_LabOfASession_TellsTheOpenPages()
    {
        var (session, student, _) = GivenDuel();
        var lab = CreateLab(ownerId: student);
        lab.SessionId = session.Id;
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);

        await _sut.StopAsync(student, lab.Id);

        await _notifier.Received(1).ChangedAsync(session);
    }

    [Fact]
    public async Task StopAsync_AlreadyStoppedLab_DoesNothing()
    {
        // Arrange
        var lab = CreateLab(ownerId: _userId, status: LabStatus.Stopped);
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);

        // Act
        await _sut.StopAsync(_userId, lab.Id);

        // Assert
        await _orchestrator.DidNotReceive().StopLabAsync(Arg.Any<string>());
        await _labRepository.DidNotReceive().SaveChangesAsync();
    }

    [Fact]
    public async Task StopAsync_LabDoesNotExist_ThrowsNotFoundException()
    {
        // Arrange
        var labId = Guid.NewGuid();
        _labRepository.GetByIdAsync(labId).Returns((LabInstance?)null);

        // Act + Assert
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.StopAsync(_userId, labId));
    }

    [Fact]
    public async Task StopAsync_LabOfAnotherUser_ThrowsNotFoundException()
    {
        // Arrange
        var lab = CreateLab(ownerId: Guid.NewGuid());
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);

        // Act + Assert
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.StopAsync(_userId, lab.Id));
        await _orchestrator.DidNotReceive().StopLabAsync(Arg.Any<string>());
    }

    // ---------- ExpireLabsAsync ----------

    [Fact]
    public async Task ExpireLabsAsync_ExpiredLabs_StopsContainersAndMarksStopped()
    {
        // Arrange
        var lab1 = CreateLab(_userId);
        var lab2 = CreateLab(Guid.NewGuid());
        _labRepository.GetExpiredRunningAsync(Arg.Any<DateTime>())
            .Returns(new List<LabInstance> { lab1, lab2 });

        // Act
        var count = await _sut.ExpireLabsAsync();

        // Assert
        Assert.Equal(2, count);
        await _orchestrator.Received(2).StopLabAsync("container-123");
        Assert.Equal(LabStatus.Stopped, lab1.Status);
        Assert.Equal(LabStatus.Stopped, lab2.Status);
        Assert.NotNull(lab1.StoppedAt);
        await _labRepository.Received(1).SaveChangesAsync();
    }

    [Fact]
    public async Task ExpireLabsAsync_NoExpiredLabs_DoesNothing()
    {
        // Arrange
        _labRepository.GetExpiredRunningAsync(Arg.Any<DateTime>())
            .Returns(new List<LabInstance>());

        // Act
        var count = await _sut.ExpireLabsAsync();

        // Assert
        Assert.Equal(0, count);
        await _orchestrator.DidNotReceive().StopLabAsync(Arg.Any<string>());
        await _labRepository.DidNotReceive().SaveChangesAsync();
    }

    [Fact]
    public async Task ExpireLabsAsync_OneContainerFailsToStop_StillStopsTheOthers()
    {
        // Arrange
        var failing = CreateLab(_userId);
        failing.ContainerId = "broken-container";
        var ok = CreateLab(Guid.NewGuid());

        _labRepository.GetExpiredRunningAsync(Arg.Any<DateTime>())
            .Returns(new List<LabInstance> { failing, ok });
        _orchestrator.StopLabAsync("broken-container")
            .Returns(Task.FromException(new Exception("Docker error")));

        // Act
        var count = await _sut.ExpireLabsAsync();

        // Assert
        Assert.Equal(1, count);
        Assert.Equal(LabStatus.Running, failing.Status);
        Assert.Equal(LabStatus.Stopped, ok.Status);
        await _labRepository.Received(1).SaveChangesAsync();
    }

    // ---------- TellRoomsAsync ----------

    [Fact]
    public async Task TellRoomsAsync_OneRoomDoesNotAnswer_StillTellsTheOthers()
    {
        _orchestrator.TellRoomAsync("broken-container", "pause").Returns(Task.FromException(new Exception("Docker error")));

        await _sut.TellRoomsAsync(new Dictionary<string, string> { ["broken-container"] = "pause", ["ok"] = "pause" });

        await _orchestrator.Received(1).TellRoomAsync("ok", "pause");
    }

    // ---------- ReconcileAsync ----------

    [Fact]
    public async Task ReconcileAsync_RunningLabWithoutContainer_IsMarkedFailed()
    {
        // Arrange
        var lab = CreateLab(_userId);
        _labRepository.GetAllRunningAsync().Returns(new List<LabInstance> { lab });
        _orchestrator.ListManagedContainersAsync().Returns(new List<ManagedContainer>());

        // Act
        await _sut.ReconcileAsync();

        // Assert
        Assert.Equal(LabStatus.Failed, lab.Status);
        Assert.NotNull(lab.StoppedAt);
        await _labRepository.Received(1).SaveChangesAsync();
    }

    [Fact]
    public async Task ReconcileAsync_ContainerWithoutRunningLab_IsRemoved()
    {
        // Arrange
        _labRepository.GetAllRunningAsync().Returns(new List<LabInstance>());
        _orchestrator.ListManagedContainersAsync().Returns(new List<ManagedContainer>
        {
            new() {ContainerId = "orphan-container", LabId = Guid.NewGuid()}
        });

        // Act
        await _sut.ReconcileAsync();

        // Assert
        await _orchestrator.Received(1).StopLabAsync("orphan-container");
    }

    [Fact]
    public async Task ReconcileAsync_MatchingLabAndContainer_IsLeftAlone()
    {
        // Arrange
        var lab = CreateLab(_userId);
        _labRepository.GetAllRunningAsync().Returns(new List<LabInstance> { lab });
        _orchestrator.ListManagedContainersAsync().Returns(new List<ManagedContainer>
        {
            new()
            {
                ContainerId = lab.ContainerId,
                LabId = lab.Id
            }
        });

        // Act
        await _sut.ReconcileAsync();

        // Assert
        Assert.Equal(LabStatus.Running, lab.Status);
        await _orchestrator.DidNotReceive().StopLabAsync(Arg.Any<string>());
        await _labRepository.DidNotReceive().SaveChangesAsync();
    }

    [Fact]
    public async Task ReconcileAsync_Always_RemovesOrphanNetworks()
    {
        // Arrange 
        _labRepository.GetAllRunningAsync().Returns(new List<LabInstance>());
        _orchestrator.ListManagedContainersAsync().Returns(new List<ManagedContainer>());

        // Act
        await _sut.ReconcileAsync();

        // Assert
        await _orchestrator.Received(1).RemoveOrphanNetworksAsync();
    }

    [Fact]
    public async Task ReconcileAsync_RunningLab_OpensTheSamePortAgain()
    {
        var lab = CreateLab(_userId);
        lab.HostPort = 20007;
        lab.ContainerPort = 55012;
        _labRepository.GetAllRunningAsync().Returns([lab]);
        _orchestrator.ListManagedContainersAsync().Returns([new ManagedContainer { ContainerId = lab.ContainerId, LabId = lab.Id }]);

        await _sut.ReconcileAsync();

        _gateway.Received(1).Open(lab.Id, _userId, 55012, 20007);
    }

    [Fact]
    public async Task StartAsync_NoFreePort_StopsTheContainer()
    {
        _roomRepository.GetPublishedBySlugAsync("nginx-welcome", Arg.Any<Guid?>()).Returns(CreateRoom());
        _orchestrator.StartLabAsync(Arg.Any<LabSpec>()).Returns(new StartedLab { ContainerId = "container-123", ContainerPort = 55012 });
        _gateway.Open(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<int>()).Returns(_ => throw new ConflictException("no port"));

        await Assert.ThrowsAsync<ConflictException>(() => _sut.StartAsync(_userId, "nginx-welcome"));

        await _orchestrator.Received(1).StopLabAsync("container-123");
        _labRepository.DidNotReceive().Add(Arg.Any<LabInstance>());
    }

    [Fact]
    public async Task StopAsync_ClosesTheLabForNewConnections()
    {
        var lab = CreateLab(_userId);
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);

        await _sut.StopAsync(_userId, lab.Id);

        _gateway.Received(1).Close(lab.Id);
    }

    private static LabInstance CreateLab(Guid ownerId, LabStatus status = LabStatus.Running)
    {
        return new LabInstance
        {
            UserId = ownerId,
            ContainerId = "container-123",
            Image = "nginx:alpine",
            HostPort = 55012,
            Status = status,
            ExpiresAt = DateTime.UtcNow.AddMinutes(60),
            LifetimeEndsAt = DateTime.UtcNow.AddMinutes(60),
            RoomId = Guid.CreateVersion7()
        };
    }

    private static Room CreateRoom(string slug = "nginx-welcome")
    {
        var room = new Room
        {
            Slug = slug,
            Title = "Nginx Welcome",
            Description = "Test room",
            Category = RoomCategory.Web,
            Difficulty = RoomDifficulty.Easy,
            Points = 10,
            Image = "nginx:alpine",
            ContainerPort = 80,
            IsPublished = true
        };

        room.Flags = [new RoomFlag { RoomId = room.Id, Key = "main", Title = "Main flag", Hint = "Look around.", Order = 0 }];
        return room;
    }

    // ---------- SubmitFlagAsync ----------

    [Fact]
    public async Task SubmitFlagAsync_LabNotFound_ThrowsNotFoundException()
    {
        // Arrange
        var labId = Guid.NewGuid();
        _labRepository.GetByIdAsync(labId).Returns((LabInstance?)null);

        // Act + Assert
        await Assert.ThrowsAsync<NotFoundException>(
            () => _sut.SubmitFlagAsync(_userId, labId, "pwnlabs{test}"));
    }

    [Fact]
    public async Task SubmitFlagAsync_LabOfAnotherUser_ThrowsNotFoundException()
    {
        // Arrange
        var lab = CreateLab(ownerId: Guid.NewGuid());
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);

        // Act + Assert
        await Assert.ThrowsAsync<NotFoundException>(
            () => _sut.SubmitFlagAsync(_userId, lab.Id, "pwnlabs{test}"));
    }

    [Fact]
    public async Task SubmitFlagAsync_MatchesOneOfTheLabFlags_ReturnsItsKeyTitleAndProgress()
    {
        // Arrange
        var lab = CreateLabWithFlags(_userId, ("history", "AA"), ("server", "BB"));
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);
        _flagGenerator.Hash("pwnlabs{server}").Returns("BB");
        GivenCaptured(lab);

        // Act
        var result = await _sut.SubmitFlagAsync(_userId, lab.Id, "pwnlabs{server}");

        // Assert
        Assert.True(result.Correct);
        Assert.Equal("server", result.FlagKey);
        Assert.Equal("Flag server", result.FlagTitle);
        Assert.False(result.AlreadyFound);
        Assert.Equal(1, result.FoundCount);
        Assert.Equal(2, result.TotalCount);
        Assert.False(result.RoomCompleted);
    }

    [Fact]
    public async Task SubmitFlagAsync_NewFlag_SavesCaptureForTheUser()
    {
        // Arrange
        var lab = CreateLabWithFlags(_userId, ("history", "AA"), ("server", "BB"));
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);
        _flagGenerator.Hash("pwnlabs{history}").Returns("AA");
        GivenCaptured(lab);

        // Act
        await _sut.SubmitFlagAsync(_userId, lab.Id, "pwnlabs{history}");

        // Assert
        _solveRepository.Received(1).AddCapture(Arg.Is<FlagCapture>(c =>
            c.UserId == _userId && c.RoomFlagId == lab.Flags[0].RoomFlagId));
        _solveRepository.DidNotReceive().Add(Arg.Any<Solve>());
        await _solveRepository.Received(1).SaveChangesAsync();
    }

    [Fact]
    public async Task SubmitFlagAsync_WrongFlag_ReturnsIncorrectWithProgressAndSavesNothing()
    {
        // Arrange
        var lab = CreateLabWithFlags(_userId, ("history", "AA"), ("server", "BB"));
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);
        _flagGenerator.Hash("pwnlabs{wrong}").Returns("CC");
        GivenCaptured(lab, "history");

        // Act
        var result = await _sut.SubmitFlagAsync(_userId, lab.Id, "pwnlabs{wrong}");

        // Assert
        Assert.False(result.Correct);
        Assert.Null(result.FlagKey);
        Assert.Equal(1, result.FoundCount);
        Assert.Equal(2, result.TotalCount);
        _solveRepository.DidNotReceive().AddCapture(Arg.Any<FlagCapture>());
        _solveRepository.DidNotReceive().Add(Arg.Any<Solve>());
        await _solveRepository.DidNotReceive().SaveChangesAsync();
    }

    [Fact]
    public async Task SubmitFlagAsync_FlagFoundBefore_ReturnsAlreadyFoundAndSavesNothing()
    {
        // Arrange
        var lab = CreateLabWithFlags(_userId, ("history", "AA"), ("server", "BB"));
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);
        _flagGenerator.Hash("pwnlabs{history}").Returns("AA");
        GivenCaptured(lab, "history");

        // Act
        var result = await _sut.SubmitFlagAsync(_userId, lab.Id, "pwnlabs{history}");

        // Assert
        Assert.True(result.Correct);
        Assert.True(result.AlreadyFound);
        Assert.Equal(1, result.FoundCount);
        _solveRepository.DidNotReceive().AddCapture(Arg.Any<FlagCapture>());
        await _solveRepository.DidNotReceive().SaveChangesAsync();
    }

    [Fact]
    public async Task SubmitFlagAsync_LastMissingFlag_SavesSolveAndReportsCompleted()
    {
        // Arrange
        var lab = CreateLabWithFlags(_userId, ("history", "AA"), ("server", "BB"));
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);
        _flagGenerator.Hash("pwnlabs{server}").Returns("BB");
        GivenCaptured(lab, "history");

        // Act
        var result = await _sut.SubmitFlagAsync(_userId, lab.Id, "pwnlabs{server}");

        // Assert
        Assert.Equal(2, result.FoundCount);
        Assert.True(result.RoomCompleted);
        _solveRepository.Received(1).Add(Arg.Is<Solve>(s =>
            s.UserId == _userId && s.RoomId == lab.RoomId));
        await _solveRepository.Received(1).SaveChangesAsync();
    }

    [Fact]
    public async Task SubmitFlagAsync_SingleFlagRoom_CorrectFlag_CompletesRoom()
    {
        // Arrange
        var lab = CreateLabWithFlags(_userId, ("main", "AABB"));
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);
        _flagGenerator.Hash("pwnlabs{right}").Returns("AABB");
        GivenCaptured(lab);

        // Act
        var result = await _sut.SubmitFlagAsync(_userId, lab.Id, "pwnlabs{right}");

        // Assert
        Assert.True(result.Correct);
        Assert.True(result.RoomCompleted);
        _solveRepository.Received(1).Add(Arg.Any<Solve>());
    }

    [Fact]
    public async Task SubmitFlagAsync_LastFlagButRoomAlreadySolved_DoesNotSaveSecondSolve()
    {
        // Arrange
        var lab = CreateLabWithFlags(_userId, ("main", "AABB"));
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);
        _flagGenerator.Hash("pwnlabs{right}").Returns("AABB");
        GivenCaptured(lab);
        _solveRepository.ExistsAsync(_userId, lab.RoomId).Returns(true);

        // Act
        var result = await _sut.SubmitFlagAsync(_userId, lab.Id, "pwnlabs{right}");

        // Assert
        Assert.True(result.RoomCompleted);
        _solveRepository.Received(1).AddCapture(Arg.Any<FlagCapture>());
        _solveRepository.DidNotReceive().Add(Arg.Any<Solve>());
    }

    [Fact]
    public async Task SubmitFlagAsync_LastFlag_LabStopsSoonInsteadOfAtItsFullTime()
    {
        var lab = CreateLabWithFlags(_userId, ("history", "AA"), ("server", "BB"));
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);
        _flagGenerator.Hash("pwnlabs{server}").Returns("BB");
        GivenCaptured(lab, "history");

        var before = DateTime.UtcNow;
        var result = await _sut.SubmitFlagAsync(_userId, lab.Id, "pwnlabs{server}");

        Assert.InRange(lab.ExpiresAt, before.AddMinutes(5), DateTime.UtcNow.AddMinutes(5));
        Assert.Equal(lab.ExpiresAt, result.LabExpiresAt);
    }

    [Fact]
    public async Task SubmitFlagAsync_LastFlagWithLessTimeLeft_DoesNotExtendTheLab()
    {
        var lab = CreateLabWithFlags(_userId, ("main", "AA"));
        var expiresAt = lab.ExpiresAt = DateTime.UtcNow.AddMinutes(2);
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);
        _flagGenerator.Hash("pwnlabs{right}").Returns("AA");
        GivenCaptured(lab);

        await _sut.SubmitFlagAsync(_userId, lab.Id, "pwnlabs{right}");

        Assert.Equal(expiresAt, lab.ExpiresAt);
    }

    [Fact]
    public async Task SubmitFlagAsync_FlagsStillMissing_LabKeepsItsTime()
    {
        var lab = CreateLabWithFlags(_userId, ("history", "AA"), ("server", "BB"));
        var expiresAt = lab.ExpiresAt;
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);
        _flagGenerator.Hash("pwnlabs{history}").Returns("AA");
        GivenCaptured(lab);

        var result = await _sut.SubmitFlagAsync(_userId, lab.Id, "pwnlabs{history}");

        Assert.Equal(expiresAt, lab.ExpiresAt);
        Assert.Null(result.LabExpiresAt);
    }

    [Fact]
    public async Task SubmitFlagAsync_RoomPlayedAgain_LabKeepsItsTime()
    {
        var lab = CreateLabWithFlags(_userId, ("main", "AA"));
        var expiresAt = lab.ExpiresAt;
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);
        _flagGenerator.Hash("pwnlabs{right}").Returns("AA");
        GivenCaptured(lab, "main");
        _solveRepository.ExistsAsync(_userId, lab.RoomId).Returns(true);

        await _sut.SubmitFlagAsync(_userId, lab.Id, "pwnlabs{right}");

        Assert.Equal(expiresAt, lab.ExpiresAt);
    }

    // ---------- ExtendAsync ----------

    [Fact]
    public async Task ExtendAsync_TheFirstHourAnyTime_TheSecondOnlyInTheLastMinutes_ThenNoMore()
    {
        var (lab, _) = GivenLabInSession(sessionMinutes: 600);
        var start = lab.ExpiresAt;

        var response = await _sut.ExtendAsync(_userId, lab.Id);
        Assert.Equal(start.AddMinutes(60), lab.ExpiresAt);
        Assert.Equal(lab.ExpiresAt, response.ExpiresAt);
        Assert.Equal(new LabExtension(60, 1, AnyTime: false, 15, UntilSessionEnds: false), response.Extension);

        await Assert.ThrowsAsync<ConflictException>(() => _sut.ExtendAsync(_userId, lab.Id));

        lab.ExpiresAt = lab.LifetimeEndsAt = DateTime.UtcNow.AddMinutes(14);
        response = await _sut.ExtendAsync(_userId, lab.Id);
        Assert.InRange(lab.ExpiresAt, DateTime.UtcNow.AddMinutes(73), DateTime.UtcNow.AddMinutes(74));
        Assert.Equal(0, response.Extension!.Left);

        lab.ExpiresAt = lab.LifetimeEndsAt = DateTime.UtcNow.AddMinutes(5);
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ExtendAsync(_userId, lab.Id));
    }

    [Fact]
    public async Task ExtendAsync_NeverPastTheEndOfTheSession()
    {
        var (lab, session) = GivenLabInSession(sessionMinutes: 80);

        await _sut.ExtendAsync(_userId, lab.Id);

        Assert.Equal(session.EndsAt, lab.ExpiresAt);
        lab.TimesExtended = 0;
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ExtendAsync(_userId, lab.Id));
        Assert.Equal(session.EndsAt, lab.ExpiresAt);
    }

    [Fact]
    public async Task ExtendAsync_IsInTheLogOfTheStudent()
    {
        var (lab, _) = GivenLabInSession(sessionMinutes: 600);

        await _sut.ExtendAsync(_userId, lab.Id);

        _sessions.Received(1).AddEvent(Arg.Is<SessionEvent>(e => e.Type == SessionEventType.TimeAdded && e.Detail == "60 min"));
    }

    [Fact]
    public async Task ExtendAsync_SolvedLab_IsRefused()
    {
        var (lab, _) = GivenLabInSession(sessionMinutes: 600);
        lab.ExpiresAt = DateTime.UtcNow.AddMinutes(5);

        await Assert.ThrowsAsync<ConflictException>(() => _sut.ExtendAsync(_userId, lab.Id));
    }

    [Fact]
    public async Task ExtendAsync_Duel_IsRefused()
    {
        var (lab, _) = GivenLabInSession(sessionMinutes: 600);
        lab.Room = CreateDuelRoom();

        await Assert.ThrowsAsync<ConflictException>(() => _sut.ExtendAsync(_userId, lab.Id));
    }

    [Fact]
    public async Task ExtendAsync_LabOfSomeoneElse_IsNotFound()
    {
        var (lab, _) = GivenLabInSession(sessionMinutes: 600);

        await Assert.ThrowsAsync<NotFoundException>(() => _sut.ExtendAsync(Guid.NewGuid(), lab.Id));
    }

    [Theory]
    [InlineData(SessionStatus.Paused)]
    [InlineData(SessionStatus.Closed)]
    public async Task ExtendAsync_SessionNotOpen_IsRefused(SessionStatus status)
    {
        var (lab, session) = GivenLabInSession(sessionMinutes: 600);
        session.Status = status;

        await Assert.ThrowsAsync<ConflictException>(() => _sut.ExtendAsync(_userId, lab.Id));
    }

    [Fact]
    public async Task ExtendAsync_StoppedLab_IsRefused()
    {
        var (lab, _) = GivenLabInSession(sessionMinutes: 600);
        lab.Status = LabStatus.Stopped;

        await Assert.ThrowsAsync<ConflictException>(() => _sut.ExtendAsync(_userId, lab.Id));
    }

    [Fact]
    public async Task ExtendAsync_TeacherWhoTriesARoom_HasNoLimitOfTimes()
    {
        var lab = CreateLab(_userId);
        lab.TimesExtended = 7;
        lab.ExpiresAt = lab.LifetimeEndsAt = DateTime.UtcNow.AddMinutes(10);
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);

        var response = await _sut.ExtendAsync(_userId, lab.Id);

        Assert.Null(response.Extension!.Left);
        Assert.InRange(lab.ExpiresAt, DateTime.UtcNow.AddMinutes(69), DateTime.UtcNow.AddMinutes(70));
    }

    private (LabInstance Lab, Session Session) GivenLabInSession(int sessionMinutes)
    {
        var session = new Session
        {
            GroupId = Guid.NewGuid(), Name = "s", DurationMinutes = sessionMinutes, Status = SessionStatus.Open,
            EndsAt = DateTime.UtcNow.AddMinutes(sessionMinutes)
        };
        var lab = CreateLab(_userId);
        lab.SessionId = session.Id;
        lab.LifetimeEndsAt = lab.ExpiresAt;
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);
        _sessions.GetForStudentAsync(_userId, session.Id).Returns(session);
        return (lab, session);
    }

    // ---------- GetMyRoomProgressAsync ----------

    [Fact]
    public async Task GetMyRoomProgressAsync_UnknownRoom_ThrowsNotFound()
    {
        // Arrange
        _roomRepository.GetPublishedBySlugAsync("nope", Arg.Any<Guid?>()).Returns((Room?)null);

        // Act + Assert
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.GetMyRoomProgressAsync(_userId, "nope"));
    }

    [Fact]
    public async Task GetMyRoomProgressAsync_ReturnsFoundKeysInRoomOrder()
    {
        // Arrange
        var room = CreateRoomWithFlags("history", "server", "premium");
        _roomRepository.GetPublishedBySlugAsync(room.Slug, Arg.Any<Guid?>()).Returns(room);
        _solveRepository.GetCapturedFlagIdsAsync(_userId, room.Id)
            .Returns(new List<Guid> { room.Flags[1].Id, room.Flags[0].Id });

        // Act
        var result = await _sut.GetMyRoomProgressAsync(_userId, room.Slug);

        // Assert
        Assert.Equal(["history", "server"], result.FoundFlags);
        Assert.Equal(3, result.TotalFlags);
        Assert.False(result.Completed);
    }

    [Fact]
    public async Task GetMyRoomProgressAsync_SolvedRoom_IsCompleted()
    {
        // Arrange
        var room = CreateRoomWithFlags("main");
        _roomRepository.GetPublishedBySlugAsync(room.Slug, Arg.Any<Guid?>()).Returns(room);
        _solveRepository.GetCapturedFlagIdsAsync(_userId, room.Id).Returns(new List<Guid> { room.Flags[0].Id });
        _solveRepository.ExistsAsync(_userId, room.Id).Returns(true);

        // Act
        var result = await _sut.GetMyRoomProgressAsync(_userId, room.Slug);

        // Assert
        Assert.True(result.Completed);
    }

    private static Room CreateRoomWithFlags(params string[] keys)
    {
        var room = CreateRoom("multi-flag-room");
        room.Flags = keys.Select((key, i) => new RoomFlag
        {
            RoomId = room.Id,
            Key = key,
            Title = $"Flag {key}",
            Hint = "Hint.",
            Order = i
        }).ToList();
        return room;
    }

    // A lab of a room whose flags have these keys; each lab flag has the given hash.
    private static LabInstance CreateLabWithFlags(Guid ownerId, params (string Key, string Hash)[] flags)
    {
        var room = CreateRoomWithFlags(flags.Select(f => f.Key).ToArray());
        var lab = CreateLab(ownerId);
        lab.RoomId = room.Id;
        lab.Room = room;
        lab.Flags = room.Flags.Select((roomFlag, i) => new LabFlag
        {
            LabInstanceId = lab.Id,
            RoomFlagId = roomFlag.Id,
            RoomFlag = roomFlag,
            FlagHash = flags[i].Hash
        }).ToList();
        return lab;
    }

    // The user has already found these flags of the lab's room.
    private void GivenCaptured(LabInstance lab, params string[] keys)
    {
        var ids = lab.Flags.Where(f => keys.Contains(f.RoomFlag!.Key)).Select(f => f.RoomFlagId).ToList();
        _solveRepository.GetCapturedFlagIdsAsync(_userId, lab.RoomId).Returns(ids);
    }

    // ---------- GetMySolvedRoomsAsync ----------

    [Fact]
    public async Task GetMySolvedRoomsAsync_ReturnsSlugsFromRepository()
    {
        // Arrange
        _solveRepository.GetSolvedRoomSlugsAsync(_userId)
            .Returns(new List<string> { "sally-shop" });

        // Act
        var result = await _sut.GetMySolvedRoomsAsync(_userId);

        // Assert
        Assert.Equal(new List<string> { "sally-shop" }, result);
    }
}
