using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ReceivedExtensions;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Labs;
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
    private readonly LabService _sut;

    private readonly Guid _userId = Guid.NewGuid();
    

    public LabServiceTests()
    {
        var options = Options.Create(new LabOptions
        {
            LifetimeMinutes = 60,
            MaxActiveLabsPerUser = 1,
            MaxActiveLabsServer = 10,
        });

        _labRepository.GetActiveByUserAsync(Arg.Any<Guid>()).Returns(new List<LabInstance>());

        _sut = new LabService(_labRepository, _orchestrator, _roomRepository, options, _flagGenerator, _solveRepository);
    }

    // ---------- StartAsync ----------

    [Fact]
    public async Task StartAsync_NoActiveLabs_StartsContainerAndSavesLab()
    {
        // Arrange
        _labRepository.CountActiveByUserAsync(_userId).Returns(0);
        _roomRepository.GetPublishedBySlugAsync("nginx-welcome").Returns(CreateRoom());
        _orchestrator.StartLabAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<string>())
            .Returns(new StartedLab
            {
                ContainerId = "container-123",
                HostPort = 55012
            });

        // Act
        var before = DateTime.UtcNow;
        var result = await _sut.StartAsync(_userId, "nginx-welcome");
        var after = DateTime.UtcNow;

        // Assert
        await _orchestrator.Received(1).StartLabAsync("nginx:alpine", Arg.Any<int>(), Arg.Any<Guid>(), _userId, Arg.Any<string>());

        _labRepository.Received(1).Add(Arg.Is<LabInstance>(l =>
            l.UserId == _userId &&
            l.ContainerId == "container-123" &&
            l.HostPort == 55012));

        await _labRepository.Received(1).SaveChangesAsync();

        Assert.Equal("http://127.0.0.1:55012", result.Url);
        Assert.InRange(result.ExpiresAt, before.AddMinutes(60), after.AddMinutes(60));
    }

    [Fact]
    public async Task StartAsync_KnownRoom_StartsContainerWithRoomImageAndPort()
    {
        // Arrange
        var userId = Guid.CreateVersion7();

        var room = CreateRoom("custom-room");
        room.Image = "pwnlabs/test-room:1";
        room.ContainerPort = 8080;

        _roomRepository.GetPublishedBySlugAsync("custom-room").Returns(room);

        _orchestrator
            .StartLabAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<string>())
            .Returns(new StartedLab { ContainerId = "container-123", HostPort = 49152 });

        // Act
        await _sut.StartAsync(userId, "custom-room");

        // Assert
        await _orchestrator.Received(1)
            .StartLabAsync("pwnlabs/test-room:1", 8080, Arg.Any<Guid>(), userId, Arg.Any<string>());

        _labRepository.Received(1).Add(Arg.Is<LabInstance>(l =>
            l.RoomId == room.Id &&
            l.Image == "pwnlabs/test-room:1"));
    }

    [Fact]
    public async Task StartAsync_ReturnsRoomSlugAndTitle()
    {
        // Arrange
        _labRepository.CountActiveByUserAsync(_userId).Returns(0);
        _roomRepository.GetPublishedBySlugAsync("nginx-welcome").Returns(CreateRoom());
        _orchestrator.StartLabAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<string>())
            .Returns(new StartedLab
            {
                ContainerId = "container-123",
                HostPort = 55012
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
        _roomRepository.GetPublishedBySlugAsync("does-not-exist").Returns((Room?)null);

        // Act + Assert
        await Assert.ThrowsAsync<NotFoundException>(
            () => _sut.StartAsync(userId, "does-not-exist"));

        await _orchestrator.DidNotReceive()
            .StartLabAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<string>());
        _labRepository.DidNotReceive().Add(Arg.Any<LabInstance>());
    }

    [Fact]
    public async Task StartAsync_ActiveLabExists_ThrowsConflictException()
    {
        // Arrange
        _labRepository.CountActiveByUserAsync(_userId).Returns(1);

        // Act + Assert
        await Assert.ThrowsAsync<ConflictException>(() => _sut.StartAsync(_userId, "nginx-welcome"));
        await _orchestrator.DidNotReceive().StartLabAsync(
            Arg.Any<string>(),
            Arg.Any<int>(), 
            Arg.Any<Guid>(), 
            Arg.Any<Guid>(),
            Arg.Any<string>()
        );
    }

    [Fact]
    public async Task StartAsync_LimitReached_MessageContainsConfiguredLimit()
    {
        // Arrange
        var options = Options.Create(new LabOptions
        {
            LifetimeMinutes = 60,
            MaxActiveLabsPerUser = 3,
        });
        var sut = new LabService(_labRepository, _orchestrator, _roomRepository, options, _flagGenerator, _solveRepository);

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
            MaxActiveLabsPerUser = 1,
        });
        var sut = new LabService(_labRepository, _orchestrator, _roomRepository, options, _flagGenerator, _solveRepository);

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
            MaxActiveLabsPerUser = 3,
            MaxActiveLabsServer = 10
        });
        var sut = new LabService(_labRepository, _orchestrator, _roomRepository, options, _flagGenerator, _solveRepository);

        var room = CreateRoom();
        var existingLab = CreateLab(_userId);
        existingLab.RoomId = room.Id;

        _labRepository.CountActiveByUserAsync(_userId).Returns(1);
        _labRepository.GetActiveByUserAsync(_userId).Returns(new List<LabInstance> { existingLab });
        _roomRepository.GetPublishedBySlugAsync("nginx-welcome").Returns(room);
        _orchestrator.StartLabAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<string>())
            .Returns(new StartedLab { ContainerId = "container-456", HostPort = 55013 });

        // Act
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            sut.StartAsync(_userId, "nginx-welcome")
        );

        // Assert
        Assert.Contains("same lab", ex.Message);
        await _orchestrator.DidNotReceive().StartLabAsync(
            Arg.Any<string>(),
            Arg.Any<int>(),
            Arg.Any<Guid>(),
            Arg.Any<Guid>(),
            Arg.Any<string>()
        );
    }

    [Fact]
    public async Task StartAsync_ActiveLabForOtherRoom_StartsContainer()
    {
        // Arrange
        var options = Options.Create(new LabOptions
        {
            LifetimeMinutes = 60,
            MaxActiveLabsPerUser = 3,
            MaxActiveLabsServer = 10
        });
        var sut = new LabService(_labRepository, _orchestrator, _roomRepository, options, _flagGenerator, _solveRepository);

        var room = CreateRoom();
        var existingLab = CreateLab(_userId);

        _labRepository.CountActiveByUserAsync(_userId).Returns(1);
        _labRepository.GetActiveByUserAsync(_userId).Returns(new List<LabInstance> { existingLab });
        _roomRepository.GetPublishedBySlugAsync("nginx-welcome").Returns(room);
        _orchestrator.StartLabAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<string>())
            .Returns(new StartedLab { ContainerId = "container-456", HostPort = 55013 });

        // Act
        await sut.StartAsync(_userId, "nginx-welcome");

        // Assert
        await _orchestrator.Received(1).StartLabAsync(
            Arg.Any<string>(),
            Arg.Any<int>(),
            Arg.Any<Guid>(),
            Arg.Any<Guid>(),
            Arg.Any<string>()
        );
    }

    [Fact]
    public async Task StartAsync_GlobalLimitReached_ThrowsConflictAndDoesNotStartContainer()
    {
        // Arrange
        var room = CreateRoom();

        _labRepository.CountActiveByUserAsync(_userId).Returns(0);   // user is under his own limit
        _labRepository.CountAllRunningAsync().Returns(10);           // host is AT MaxActiveLabsTotal
        _roomRepository.GetPublishedBySlugAsync("nginx-welcome").Returns(room);
        _orchestrator.StartLabAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<string>())
            .Returns(new StartedLab { ContainerId = "container-789", HostPort = 55014 });

        // Act
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            _sut.StartAsync(_userId, "nginx-welcome")
        );

        // Assert
        Assert.Contains("full capacity", ex.Message);
        await _orchestrator.DidNotReceive().StartLabAsync(
            Arg.Any<string>(),
            Arg.Any<int>(),
            Arg.Any<Guid>(),
            Arg.Any<Guid>(),
            Arg.Any<string>()
        );
    }

    [Fact]
    public async Task StartAsync_GlobalLimitExceeded_ThrowsConflictAndDoesNotStartContainer()
    {
        // Arrange
        var room = CreateRoom();

        _labRepository.CountActiveByUserAsync(_userId).Returns(0);   // user is under his own limit
        _labRepository.CountAllRunningAsync().Returns(11);           // host is ABOVE MaxActiveLabsServer (10)
        _roomRepository.GetPublishedBySlugAsync("nginx-welcome").Returns(room);
        _orchestrator.StartLabAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<string>())
            .Returns(new StartedLab { ContainerId = "container-790", HostPort = 55015 });

        // Act
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            _sut.StartAsync(_userId, "nginx-welcome")
        );

        // Assert
        Assert.Contains("full capacity", ex.Message);
        await _orchestrator.DidNotReceive().StartLabAsync(
            Arg.Any<string>(),
            Arg.Any<int>(),
            Arg.Any<Guid>(),
            Arg.Any<Guid>(),
            Arg.Any<string>()
        );
    }

    [Fact]
    public async Task StartAsync_GeneratesFlag_PassesItToOrchestrator()
    {
        // Arrange
        _flagGenerator.Generate().Returns("pwnlabs{test-flag}");
        _roomRepository.GetPublishedBySlugAsync("nginx-welcome").Returns(CreateRoom());
        _orchestrator.StartLabAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<string>())
            .Returns(new StartedLab { ContainerId = "container-123", HostPort = 55012 });

        // Act
        await _sut.StartAsync(_userId, "nginx-welcome");

        // Assert
        _flagGenerator.Received(1).Generate();
        await _orchestrator.Received(1).StartLabAsync(
            Arg.Any<string>(),
            Arg.Any<int>(),
            Arg.Any<Guid>(),
            Arg.Any<Guid>(),
            "pwnlabs{test-flag}"
        );
    }

    [Fact]
    public async Task StartAsync_GeneratesFlag_SavesItsHashOnTheLab()
    {
        // Arrange
        _flagGenerator.Generate().Returns("pwnlabs{test-flag}");
        _flagGenerator.Hash("pwnlabs{test-flag}").Returns("hash-of-test-flag");
        _roomRepository.GetPublishedBySlugAsync("nginx-welcome").Returns(CreateRoom());
        _orchestrator.StartLabAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<string>())
            .Returns(new StartedLab { ContainerId = "container-123", HostPort = 55012 });

        // Act
        await _sut.StartAsync(_userId, "nginx-welcome");

        // Assert
        _labRepository.Received(1).Add(Arg.Is<LabInstance>(l =>
            l.FlagHash == "hash-of-test-flag"));
    }

    // ---------- GetMyLabsAsync ----------

    [Fact]
    public async Task GetMyLabsAsync_ReturnsActiveLabsOfUser()
    {
        // Arrange
        var labs = new List<LabInstance> { CreateLab(_userId), CreateLab(_userId) };
        _labRepository.GetActiveByUserAsync(_userId).Returns(labs);

        // Act
        var result = await _sut.GetMyLabsAsync(_userId);

        // Assert
        Assert.Equal(2, result.Count);
        Assert.All(result, r => Assert.Equal("http://127.0.0.1:55012", r.Url));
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
            RoomId = Guid.CreateVersion7()
        };
    }

    private static Room CreateRoom(string slug = "nginx-welcome")
    {
        return new Room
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
    public async Task SubmitFlagAsync_CorrectFlag_ReturnsCorrect()
    {
        // Arrange
        var lab = CreateLab(ownerId: _userId);
        lab.FlagHash = "AABB";
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);
        _flagGenerator.Hash("pwnlabs{right}").Returns("AABB");

        // Act
        var result = await _sut.SubmitFlagAsync(_userId, lab.Id, "pwnlabs{right}");

        // Assert
        Assert.True(result.Correct);
    }

    [Fact]
    public async Task SubmitFlagAsync_WrongFlag_ReturnsIncorrect()
    {
        // Arrange
        var lab = CreateLab(ownerId: _userId);
        lab.FlagHash = "AABB";
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);
        _flagGenerator.Hash("pwnlabs{wrong}").Returns("CCDD");

        // Act
        var result = await _sut.SubmitFlagAsync(_userId, lab.Id, "pwnlabs{wrong}");

        // Assert
        Assert.False(result.Correct);
    }
    
    [Fact]
    public async Task SubmitFlagAsync_CorrectFlag_SavesSolve()
    {
        // Arrange
        var lab = CreateLab(ownerId: _userId);
        lab.FlagHash = "AABB";
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);
        _flagGenerator.Hash("pwnlabs{right}").Returns("AABB");

        // Act
        await _sut.SubmitFlagAsync(_userId, lab.Id, "pwnlabs{right}");

        // Assert
        _solveRepository.Received(1).Add(Arg.Is<Solve>(s =>
            s.UserId == _userId && s.RoomId == lab.RoomId));
        await _solveRepository.Received(1).SaveChangesAsync();
    }

    [Fact]
    public async Task SubmitFlagAsync_WrongFlag_ReturnsIncorrectAndSavesNothing()
    {
        // Arrange
        var lab = CreateLab(ownerId: _userId);
        lab.FlagHash = "AABB";
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);
        _flagGenerator.Hash("pwnlabs{wrong}").Returns("CCDD");

        // Act
        var result = await _sut.SubmitFlagAsync(_userId, lab.Id, "pwnlabs{wrong}");

        // Assert
        Assert.False(result.Correct);
        _solveRepository.DidNotReceive().Add(Arg.Any<Solve>());
    }

    [Fact]
    public async Task SubmitFlagAsync_AlreadySolved_ReturnsCorrectAndDoesNotSaveSecondSolve()
    {
        // Arrange
        var lab = CreateLab(ownerId: _userId);
        lab.FlagHash = "AABB";
        _labRepository.GetByIdAsync(lab.Id).Returns(lab);
        _flagGenerator.Hash("pwnlabs{right}").Returns("AABB");
        _solveRepository.ExistsAsync(_userId, lab.RoomId).Returns(true);

        // Act
        var result = await _sut.SubmitFlagAsync(_userId, lab.Id, "pwnlabs{right}");

        // Assert
        Assert.True(result.Correct);
        _solveRepository.DidNotReceive().Add(Arg.Any<Solve>());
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
