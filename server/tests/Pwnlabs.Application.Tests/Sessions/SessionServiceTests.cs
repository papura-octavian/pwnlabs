using Microsoft.Extensions.Options;
using NSubstitute;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Sessions;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Tests.Sessions;

public class SessionServiceTests
{
    private readonly ISessionRepository _sessions = Substitute.For<ISessionRepository>();
    private readonly ILabService _labs = Substitute.For<ILabService>();
    private readonly IDesktopRepository _desktops = Substitute.For<IDesktopRepository>();
    private readonly SessionService _sut;
    private readonly Guid _teacherId = Guid.NewGuid();
    private readonly User _ana = Student("Pop Ana");
    private readonly User _dan = Student("Rus Dan");
    private readonly Room _room = new()
    {
        Slug = "web", Title = "Web", Description = "d", Points = 30, Image = "i", ContainerPort = 80, IsPublished = true
    };

    public SessionServiceTests()
    {
        for (var i = 0; i < 3; i++)
        {
            _room.Flags.Add(new RoomFlag { RoomId = _room.Id, Key = $"f{i}", Title = $"Flag {i}", Hint = "look here", Order = i });
        }

        _sessions.GetCapturesAsync(Arg.Any<Guid>()).Returns([]);
        _sessions.GetRunningLabsAsync(Arg.Any<Guid>()).Returns([]);
        _sessions.GetEventsAsync(Arg.Any<Guid>(), Arg.Any<Guid?>()).Returns([]);
        _desktops.GetAllAsync(Arg.Any<Guid?>()).Returns([]);
        _sut = new SessionService(_sessions, Substitute.For<IGroupRepository>(), Substitute.For<IRoomRepository>(),
            Substitute.For<ILabRepository>(), Substitute.For<ILabOrchestrator>(), _labs,
            _desktops, Substitute.For<IDesktopService>(), Substitute.For<ISessionNotifier>(),
            Options.Create(new SessionOptions()), Options.Create(new LabOptions { LifetimeMinutes = 60 }), Options.Create(new DesktopOptions()));
    }

    [Fact]
    public async Task OpenAsync_StartsTheClock()
    {
        var session = GivenSession(SessionStatus.Draft);

        await _sut.OpenAsync(_teacherId, session.Id);

        Assert.Equal(SessionStatus.Open, session.Status);
        Assert.Equal(TimeSpan.FromMinutes(50), session.EndsAt - session.OpenedAt);
    }

    [Fact]
    public async Task OpenAsync_ClosedSession_IsRefused()
    {
        var session = GivenSession(SessionStatus.Closed);
        await Assert.ThrowsAsync<ConflictException>(() => _sut.OpenAsync(_teacherId, session.Id));
    }

    [Fact]
    public async Task ResumeAsync_GivesThePauseBackToTheSessionAndTheLabs()
    {
        var session = GivenSession(SessionStatus.Paused);
        session.PausedAt = DateTime.UtcNow.AddMinutes(-10);
        var endsAt = session.EndsAt!.Value;
        var lab = GivenLab(session, _ana);
        var labEnd = lab.ExpiresAt;

        await _sut.ResumeAsync(_teacherId, session.Id);

        Assert.InRange((session.EndsAt!.Value - endsAt).TotalMinutes, 9.99, 10.1);
        Assert.InRange((lab.ExpiresAt - labEnd).TotalMinutes, 9.99, 10.1);
    }

    [Fact]
    public async Task ExtendAsync_OneStudent_OnlyTheirSessionAndLabGetLonger()
    {
        var session = GivenSession(SessionStatus.Open);
        var lab = GivenLab(session, _ana);
        lab.ExpiresAt = session.EndsAt!.Value;

        await _sut.ExtendAsync(_teacherId, session.Id, new ExtendRequest { Minutes = 5, StudentId = _ana.Id });
        await _sut.ExtendAsync(_teacherId, session.Id, new ExtendRequest { Minutes = 5, StudentId = _ana.Id });

        Assert.Equal(session.EndsAt.Value.AddMinutes(10), SessionRules.EndFor(session, _ana.Id));
        Assert.Equal(session.EndsAt, SessionRules.EndFor(session, _dan.Id));
        Assert.Equal(session.EndsAt.Value.AddMinutes(10), lab.ExpiresAt);
    }

    [Fact]
    public async Task ExtendAsync_LabThatStopsAfterItsLastFlag_IsNotProlonged()
    {
        var session = GivenSession(SessionStatus.Open);
        var lab = GivenLab(session, _ana);
        var soon = lab.ExpiresAt = DateTime.UtcNow.AddMinutes(3);

        await _sut.ExtendAsync(_teacherId, session.Id, new ExtendRequest { Minutes = 10 });

        Assert.Equal(soon, lab.ExpiresAt);
    }

    [Fact]
    public async Task CloseFinishedAsync_WaitsForTheStudentWithExtraTime()
    {
        var session = GivenSession(SessionStatus.Open);
        session.EndsAt = DateTime.UtcNow.AddMinutes(-1);
        session.Extensions.Add(new SessionExtension { SessionId = session.Id, StudentId = _ana.Id, Minutes = 5 });
        _sessions.GetOpenAsync().Returns([session]);
        var lab = GivenLab(session, _ana);

        Assert.Equal(0, await _sut.CloseFinishedAsync());
        Assert.Throws<ConflictException>(() => SessionRules.EnsureCanWork(session, _dan.Id, DateTime.UtcNow));
        SessionRules.EnsureCanWork(session, _ana.Id, DateTime.UtcNow);

        session.Extensions.Clear();
        Assert.Equal(1, await _sut.CloseFinishedAsync());
        Assert.Equal(SessionStatus.Closed, session.Status);
        await _labs.Received(1).StopManyAsync(Arg.Is<IReadOnlyList<LabInstance>>(l => l.Single() == lab));
    }

    [Fact]
    public async Task Leaderboard_PointsInProportion_AndFirstOneThereIsAhead()
    {
        var session = GivenSession(SessionStatus.Open);
        var start = DateTime.UtcNow;
        _sessions.GetCapturesAsync(session.Id).Returns([Capture(_ana, 0, start.AddMinutes(5)), Capture(_dan, 1, start.AddMinutes(2))]);

        var board = await _sut.GetBoardAsync(_teacherId, session.Id);

        Assert.Equal(["Rus Dan", "Pop Ana"], board.Rows.Select(r => r.Name));
        Assert.All(board.Rows, r => Assert.Equal(10, r.Points));
    }

    [Fact]
    public async Task Exam_HidesTheLeaderboardAndTheHints()
    {
        var session = GivenSession(SessionStatus.Open);
        session.IsExam = true;
        _sessions.GetForStudentAsync(_ana.Id, session.Id).Returns(session);

        Assert.Null((await _sut.GetForStudentAsync(_ana.Id, session.Id)).Leaderboard);
        Assert.All((await _sut.GetRoomForStudentAsync(_ana.Id, session.Id, "web")).Room.Flags, f => Assert.Equal("", f.Hint));
    }

    private Session GivenSession(SessionStatus status)
    {
        var group = new Group { Name = "12B", ClassCode = "K7X-9QM", TeacherId = _teacherId, Students = [_ana, _dan] };
        var session = new Session
        {
            GroupId = group.Id, Group = group, Name = "Lesson", DurationMinutes = 50, Status = status,
            OpenedAt = DateTime.UtcNow, EndsAt = DateTime.UtcNow.AddMinutes(50)
        };
        session.Rooms.Add(new SessionRoom { SessionId = session.Id, RoomId = _room.Id, Room = _room });
        _sessions.GetAsync(_teacherId, session.Id).Returns(session);
        return session;
    }

    private LabInstance GivenLab(Session session, User student)
    {
        var lab = new LabInstance
        {
            UserId = student.Id, ContainerId = "c", Image = "i", RoomId = _room.Id, SessionId = session.Id, ExpiresAt = DateTime.UtcNow.AddMinutes(40)
        };
        _sessions.GetRunningLabsAsync(session.Id).Returns([lab]);
        return lab;
    }

    private FlagCapture Capture(User student, int flag, DateTime at) =>
        new() { UserId = student.Id, RoomFlagId = _room.Flags[flag].Id, CapturedAt = at };

    private static User Student(string name) => new()
    {
        FullName = name, Username = name, NormalizedUsername = name, PasswordHash = "x", Role = UserRole.Student
    };
}
