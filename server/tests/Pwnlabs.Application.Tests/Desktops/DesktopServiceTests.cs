using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Application.Server;
using Pwnlabs.Application.Tests.Server;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Tests.Desktops;

public class DesktopServiceTests
{
    private readonly IDesktopRepository _desktops = Substitute.For<IDesktopRepository>();
    private readonly IDesktopOrchestrator _orchestrator = Substitute.For<IDesktopOrchestrator>();
    private readonly ISessionRepository _sessions = Substitute.For<ISessionRepository>();
    private readonly ILabRepository _labs = Substitute.For<ILabRepository>();
    private readonly ILabOrchestrator _images = Substitute.For<ILabOrchestrator>();
    private readonly DesktopScreens _screens = new();
    private readonly IServerCapacity _capacity = Capacity.Of(desktops: 2, memoryMb: 4000);
    private readonly DesktopService _sut;
    private readonly Guid _teacherId = Guid.NewGuid();
    private readonly User _student = new() { Username = "ana", NormalizedUsername = "ANA", PasswordHash = "h", Role = UserRole.Student };
    private readonly Session _session;

    public DesktopServiceTests()
    {
        var group = new Group { TeacherId = _teacherId, Name = "g", ClassCode = "K7X-9QM" };
        group.Students.Add(_student);
        _session = new Session
        {
            GroupId = group.Id, Group = group, Name = "s", DurationMinutes = 50, Status = SessionStatus.Open,
            EndsAt = DateTime.UtcNow.AddMinutes(50), HasDesktop = true
        };
        _sessions.GetForStudentAsync(_student.Id, _session.Id).Returns(_session);
        _sessions.GetAsync(_teacherId, _session.Id).Returns(_session);
        _desktops.GetByUserAsync(Arg.Any<Guid>()).Returns((Desktop?)null);
        _labs.GetActiveByUserAsync(Arg.Any<Guid>()).Returns([]);
        _orchestrator.StartAsync(Arg.Any<Guid>()).Returns(new StartedDesktop(1, 2));
        _images.ImageExistsAsync(Arg.Any<string>()).Returns(true);
        _sut = new DesktopService(_desktops, _orchestrator, _images, _sessions, _labs, Substitute.For<ISessionNotifier>(), _screens, _capacity,
            Options.Create(new DesktopOptions { IdleMinutes = 15, UsualMemoryMb = 1300 }), NullLogger<DesktopService>.Instance);
    }

    [Fact]
    public async Task Start_EveryPlaceTaken_ThrowsConflict()
    {
        _capacity.GetUseAsync().Returns(new ServerUse(0, 2, 0));
        await Assert.ThrowsAsync<ConflictException>(() => _sut.StartAsync(_student.Id, _session.Id));
        await _orchestrator.DidNotReceive().StartAsync(Arg.Any<Guid>());
    }

    [Fact]
    public async Task Start_LabsUseTheMemory_ThrowsConflict()
    {
        _capacity.GetUseAsync().Returns(new ServerUse(20, 0, 2701));
        await Assert.ThrowsAsync<ConflictException>(() => _sut.StartAsync(_student.Id, _session.Id));
        await _orchestrator.DidNotReceive().StartAsync(Arg.Any<Guid>());
    }

    [Fact]
    public async Task Start_SessionWithoutDesktops_ThrowsConflict()
    {
        _session.HasDesktop = false;
        await Assert.ThrowsAsync<ConflictException>(() => _sut.StartAsync(_student.Id, _session.Id));
    }

    [Fact]
    public async Task Start_ContainerFails_GivesThePlaceBack()
    {
        _orchestrator.StartAsync(Arg.Any<Guid>()).Returns<StartedDesktop>(_ => throw new InvalidOperationException("no image"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.StartAsync(_student.Id, _session.Id));
        _desktops.Received(1).Remove(Arg.Any<Desktop>());
    }

    [Fact]
    public async Task Watch_IsWrittenInTheLog()
    {
        GivenRunningDesktop();
        Assert.Equal(2, (await _sut.WatchAsync(_teacherId, _session.Id, _student.Id)).Port);
        _sessions.Received(1).AddEvent(Arg.Is<SessionEvent>(e => e.Type == SessionEventType.ScreenWatched && e.StudentId == _student.Id));
    }

    [Fact]
    public async Task Watch_AnotherTeacher_IsNotFound()
    {
        GivenRunningDesktop();
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.WatchAsync(Guid.NewGuid(), _session.Id, _student.Id));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public async Task StopIdle_OnlyWhenNobodyWorksOnIt(bool screenOpen, int stopped)
    {
        var desktop = GivenRunningDesktop();
        desktop.CreatedAt = DateTime.UtcNow.AddMinutes(-20);
        if (screenOpen) _screens.Open(desktop.Id);
        Assert.Equal(stopped, await _sut.StopIdleAsync());
    }

    // ---------- a teacher who tries a room, outside any session ----------

    [Fact]
    public async Task Start_WithoutSession_ReachesTheLabsOfTheTeacher()
    {
        var room = new Room { Slug = "long-corridor", Title = "r", Description = "d", Image = "i", ContainerPort = 8000, Ports = [22, 8000] };
        var lab = new LabInstance { UserId = _teacherId, RoomId = room.Id, Room = room, ContainerId = "c", Image = "i", ExpiresAt = DateTime.UtcNow.AddHours(1), LifetimeEndsAt = DateTime.UtcNow.AddHours(1) };
        _labs.GetActiveByUserAsync(_teacherId).Returns([lab]);

        await _sut.StartAsync(_teacherId, null);

        _desktops.Received(1).Add(Arg.Is<Desktop>(d => d.UserId == _teacherId && d.SessionId == null));
        await _orchestrator.Received(1).LinkAsync(Arg.Any<Guid>(), lab, "long-corridor", 8000, Arg.Is<IReadOnlyList<int>>(p => p.SequenceEqual(new[] { 22, 8000 })));
        _sessions.DidNotReceive().AddEvent(Arg.Any<SessionEvent>());
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(2, false)]
    public async Task WithoutSession_ServerHasNoKali_IsNotOfferedAndDoesNotStart(int desktops, bool hasImage)
    {
        _capacity.GetLimitsAsync().Returns(new ServerLimits(4000, 4000, 100, 10, desktops));
        _images.ImageExistsAsync(Arg.Any<string>()).Returns(hasImage);

        Assert.False(await _sut.IsOfferedAsync());
        var error = await Assert.ThrowsAsync<ConflictException>(() => _sut.StartAsync(_teacherId, null));
        Assert.Equal("This server has no Kali desktops.", error.Message);
    }

    [Fact]
    public async Task Get_TellsOnlyAboutTheDesktopOfThatPlace()
    {
        GivenRunningDesktop();
        Assert.True((await _sut.GetAsync(_student.Id, _session.Id)).IsRunning);
        Assert.False((await _sut.GetAsync(_student.Id, null)).IsRunning);
    }

    private Desktop GivenRunningDesktop()
    {
        var desktop = new Desktop { UserId = _student.Id, SessionId = _session.Id, ScreenPort = 1, WatchPort = 2 };
        _desktops.GetByUserAsync(_student.Id).Returns(desktop);
        _desktops.GetAllAsync(Arg.Any<Guid?>()).Returns([desktop]);
        return desktop;
    }
}
