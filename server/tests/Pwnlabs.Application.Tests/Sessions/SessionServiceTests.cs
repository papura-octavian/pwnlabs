using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;
using NSubstitute;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Auth;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Sessions;
using Pwnlabs.Application.Server;
using Pwnlabs.Application.Tests.Server;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Tests.Sessions;

public class SessionServiceTests
{
    private readonly ISessionRepository _sessions = Substitute.For<ISessionRepository>();
    private readonly ILabService _labs = Substitute.For<ILabService>();
    private readonly IDesktopRepository _desktops = Substitute.For<IDesktopRepository>();
    private readonly ISessionNotifier _notifier = Substitute.For<ISessionNotifier>();
    private readonly SessionService _sut;
    private readonly Guid _teacherId = Guid.NewGuid();
    private readonly User _ana = Student("Pop Ana");
    private readonly User _dan = Student("Rus Dan");
    private readonly Room _room = new()
    {
        Slug = "web", Title = "Web", Description = "d", Points = 30, Image = "i", ContainerPort = 80, IsPublished = true
    };

    private readonly IGroupRepository _groups = Substitute.For<IGroupRepository>();
    private readonly IRoomRepository _rooms = Substitute.For<IRoomRepository>();
    private readonly SessionOptions _options = new();
    private readonly IAiRepository _aiKeys = Substitute.For<IAiRepository>();
    private readonly IRefreshTokenRepository _refreshTokens = Substitute.For<IRefreshTokenRepository>();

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
        _sessions.GetTriedRoomsAsync(Arg.Any<Guid>()).Returns([]);
        _sessions.CountSolvesAsync(Arg.Any<Guid>()).Returns([]);
        _sut = new SessionService(_sessions, _groups, _rooms, _labs,
            _desktops, Substitute.For<IDesktopService>(), _notifier, Capacity.Of(),
            Options.Create(_options), Options.Create(new LabOptions { LifetimeMinutes = 60 }), _refreshTokens, Options.Create(new SignInOptions()), _aiKeys);
    }

    [Fact]
    public async Task CreateAsync_TakesManyRoomsForManyDays()
    {
        var request = GivenRequest(rooms: 120, minutes: 5 * 24 * 60);

        Assert.True(Validator.TryValidateObject(request, new ValidationContext(request), null, validateAllProperties: true));
        var session = await _sut.CreateAsync(_teacherId, request);

        Assert.Equal(120, session.RoomCount);
        Assert.Equal(7200, session.DurationMinutes);
    }

    [Fact]
    public async Task CreateAsync_LongerThanTheServerAllows_IsRefused()
    {
        _options.MaxDurationMinutes = 60;

        await _sut.CreateAsync(_teacherId, GivenRequest(rooms: 1, minutes: 60));
        await Assert.ThrowsAsync<ConflictException>(() => _sut.CreateAsync(_teacherId, GivenRequest(rooms: 1, minutes: 61)));
    }

    [Fact]
    public async Task OpenAsync_StartsTheClock()
    {
        var session = GivenSession(SessionStatus.Draft);

        await _sut.OpenAsync(_teacherId, session.Id);

        Assert.Equal(SessionStatus.Open, session.Status);
        Assert.Equal(TimeSpan.FromMinutes(50), session.EndsAt - session.OpenedAt);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OpenAsync_Exam_LeavesEachStudentWithOneSignIn(bool isExam)
    {
        var session = GivenSession(SessionStatus.Draft);
        session.IsExam = isExam;

        await _sut.OpenAsync(_teacherId, session.Id);

        await _refreshTokens.Received(isExam ? 1 : 0).KeepNewestAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { _ana.Id, _dan.Id })), TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task SetDesktopAsync_OnlyBeforeTheSessionOpens()
    {
        var draft = GivenSession(SessionStatus.Draft);
        await _sut.SetDesktopAsync(_teacherId, draft.Id, true);
        Assert.True(draft.HasDesktop);
        await _sut.SetDesktopAsync(_teacherId, draft.Id, false);
        Assert.False(draft.HasDesktop);

        var open = GivenSession(SessionStatus.Open);
        await Assert.ThrowsAsync<ConflictException>(() => _sut.SetDesktopAsync(_teacherId, open.Id, true));
    }

    [Fact]
    public async Task AiAnswers_AreCountedOnlyWithAKey_AndTheTeacherCanGiveMore()
    {
        var session = GivenSession(SessionStatus.Open);
        _sessions.GetForStudentAsync(_ana.Id, session.Id).Returns(session);
        async Task<AiAnswers?> AnswersAsync() => (await _sut.GetRoomForStudentAsync(_ana.Id, session.Id, "web")).AiAnswers;

        _room.UsesAi = true;
        _aiKeys.CountAsync(session.Id, _ana.Id).Returns(38);
        _aiKeys.GetKeyAsync(_teacherId).Returns(new TeacherAiKey { TeacherId = _teacherId, Address = "https://x", LockedKey = "x", KeyEnding = "", Model = "m" });
        Assert.Null(await AnswersAsync());

        _rooms.GetChosenModelAsync(_teacherId, _room).Returns(new ChosenModel("m", WithKey: true));
        Assert.Equal(new AiAnswers(38, 100), await AnswersAsync());

        await _sut.SetAiAnswersAsync(_teacherId, session.Id, 140);
        Assert.Equal(new AiAnswers(38, 140), await AnswersAsync());
        await _notifier.Received(1).ChangedAsync(session);

        session.Status = SessionStatus.Closed;
        Assert.Null(await AnswersAsync());
        await Assert.ThrowsAsync<ConflictException>(() => _sut.SetAiAnswersAsync(_teacherId, session.Id, 10));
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
    public async Task ExtendAsync_TakesAnExactTimeAway_AndNoLabOutlivesTheNewEnd()
    {
        var session = GivenSession(SessionStatus.Open);
        var endsAt = session.EndsAt!.Value;
        var lab = GivenLab(session, _ana);

        await _sut.ExtendAsync(_teacherId, session.Id, new ExtendRequest { Minutes = -17 });

        Assert.Equal(endsAt.AddMinutes(-17), session.EndsAt);
        Assert.Equal(session.EndsAt, lab.ExpiresAt);
    }

    [Fact]
    public async Task ExtendAsync_AfterAPause_TheLabKeepsTheTimeOfThePause()
    {
        var session = GivenSession(SessionStatus.Paused);
        session.EndsAt = DateTime.UtcNow.AddMinutes(300);
        session.PausedAt = DateTime.UtcNow.AddMinutes(-30);
        var lab = GivenLab(session, _ana);
        lab.ExpiresAt = lab.LifetimeEndsAt;

        await _sut.ResumeAsync(_teacherId, session.Id);
        var end = lab.ExpiresAt;
        await _sut.ExtendAsync(_teacherId, session.Id, new ExtendRequest { Minutes = 5 });

        Assert.Equal(end, lab.ExpiresAt);
    }

    [Fact]
    public async Task ExtendLabsAsync_OneLab_GetsAnHourEachTime_AndTheStudentLosesNoTurn()
    {
        var session = GivenLongSession();
        var (ana, dan) = GivenTwoLabs(session);
        var start = ana.ExpiresAt;

        await _sut.ExtendLabsAsync(_teacherId, session.Id, ana.Id);
        await _sut.ExtendLabsAsync(_teacherId, session.Id, ana.Id);
        await _sut.ExtendLabsAsync(_teacherId, session.Id, ana.Id);

        Assert.Equal(start.AddHours(3), ana.ExpiresAt);
        Assert.Equal(0, ana.TimesExtended);
        Assert.Equal(dan.LifetimeEndsAt, dan.ExpiresAt);
    }

    [Fact]
    public async Task ExtendLabsAsync_All_LeavesOutTheSolvedOnes()
    {
        var session = GivenLongSession();
        var (ana, dan) = GivenTwoLabs(session);
        var start = ana.ExpiresAt;
        var soon = dan.ExpiresAt = DateTime.UtcNow.AddMinutes(4);

        await _sut.ExtendLabsAsync(_teacherId, session.Id, null);

        Assert.Equal(start.AddHours(1), ana.ExpiresAt);
        Assert.Equal(soon, dan.ExpiresAt);
    }

    [Fact]
    public async Task ExtendLabsAsync_StopsAtTheEndOfTheSession_AndFollowsItLater()
    {
        var session = GivenSession(SessionStatus.Open);
        session.EndsAt = DateTime.UtcNow.AddMinutes(80);
        var (ana, _) = GivenTwoLabs(session);

        await _sut.ExtendLabsAsync(_teacherId, session.Id, ana.Id);
        Assert.Equal(session.EndsAt, ana.ExpiresAt);
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ExtendLabsAsync(_teacherId, session.Id, ana.Id));

        await _sut.ExtendAsync(_teacherId, session.Id, new ExtendRequest { Minutes = 20 });
        Assert.Equal(session.EndsAt, ana.ExpiresAt);
    }

    [Fact]
    public async Task ExtendLabsAsync_LabOfAnotherSession_IsNotFound()
    {
        var session = GivenLongSession();
        GivenTwoLabs(session);

        await Assert.ThrowsAsync<NotFoundException>(() => _sut.ExtendLabsAsync(_teacherId, session.Id, Guid.NewGuid()));
    }

    [Fact]
    public async Task ExtendLabsAsync_SessionOfAnotherTeacher_IsNotFound()
    {
        var session = GivenLongSession();
        var (ana, _) = GivenTwoLabs(session);

        await Assert.ThrowsAsync<NotFoundException>(() => _sut.ExtendLabsAsync(Guid.NewGuid(), session.Id, ana.Id));
    }

    [Fact]
    public async Task ExtendLabsAsync_Duel_BothPlayersAndTheClockOfTheRoomGetTheTime()
    {
        var session = GivenLongSession();
        GivenDuel(session);
        var duel = await _sessions.GetRunningLabsAsync(session.Id);
        foreach (var lab in duel) lab.ExpiresAt = lab.LifetimeEndsAt = session.OpenedAt!.Value.AddMinutes(60);
        IReadOnlyDictionary<string, string>? told = null;
        await _labs.TellRoomsAsync(Arg.Do<IReadOnlyDictionary<string, string>>(t => told = t));

        await _sut.ExtendLabsAsync(_teacherId, session.Id, duel[0].Id);

        Assert.Equal(duel[0].ExpiresAt, duel[1].ExpiresAt);
        var words = told!["arena"].Split(' ');
        Assert.Equal(["add", "3600"], words[..2]);
        Assert.InRange(int.Parse(words[2]), 120 * 60 - 5, 120 * 60);
    }

    [Fact]
    public async Task Board_TellsWhatEachRunningLabCanGet()
    {
        var session = GivenSession(SessionStatus.Open);
        session.EndsAt = DateTime.UtcNow.AddMinutes(80);
        var (ana, dan) = GivenTwoLabs(session);
        dan.ExpiresAt = DateTime.UtcNow.AddMinutes(4);

        var board = await _sut.GetBoardAsync(_teacherId, session.Id);

        Assert.Equal(60, board.LabExtendMinutes);
        Assert.Equal([new RunningLab(ana.Id, 0, ana.ExpiresAt, 20, false)], board.Students.Single(s => s.StudentId == _ana.Id).Labs);
        Assert.Equal([new RunningLab(dan.Id, 0, dan.ExpiresAt, 60, true)], board.Students.Single(s => s.StudentId == _dan.Id).Labs);
    }

    private Session GivenLongSession()
    {
        var session = GivenSession(SessionStatus.Open);
        session.EndsAt = session.OpenedAt!.Value.AddHours(10);
        return session;
    }

    private (LabInstance Ana, LabInstance Dan) GivenTwoLabs(Session session)
    {
        var (ana, dan) = (GivenLab(session, _ana), GivenLab(session, _dan));
        dan.ContainerId = "d";
        ana.ExpiresAt = ana.LifetimeEndsAt;
        dan.ExpiresAt = dan.LifetimeEndsAt;
        _sessions.GetRunningLabsAsync(session.Id).Returns([ana, dan]);
        return (ana, dan);
    }

    [Fact]
    public async Task ExtendAsync_TakenAwayFromOneStudent_TheOthersKeepTheirs()
    {
        var session = GivenSession(SessionStatus.Open);

        await _sut.ExtendAsync(_teacherId, session.Id, new ExtendRequest { Minutes = -10, StudentId = _ana.Id });

        Assert.Equal(session.EndsAt!.Value.AddMinutes(-10), SessionRules.EndFor(session, _ana.Id));
        Assert.Equal(session.EndsAt, SessionRules.EndFor(session, _dan.Id));
        Assert.Equal(session.EndsAt, SessionRules.LastEnd(session));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExtendAsync_MoreThanWhatIsLeft_IsRefused(bool forOneStudent)
    {
        var session = GivenSession(SessionStatus.Open);

        await Assert.ThrowsAsync<ConflictException>(() => _sut.ExtendAsync(_teacherId, session.Id,
            new ExtendRequest { Minutes = -50, StudentId = forOneStudent ? _ana.Id : null }));

        await _sessions.DidNotReceive().SaveChangesAsync();
    }

    [Fact]
    public async Task ExtendAsync_TimeTakenAway_ReachesTheDuel()
    {
        var session = GivenSession(SessionStatus.Open);
        GivenDuel(session);
        IReadOnlyDictionary<string, string>? told = null;
        await _labs.TellRoomsAsync(Arg.Do<IReadOnlyDictionary<string, string>>(t => told = t));

        await _sut.ExtendAsync(_teacherId, session.Id, new ExtendRequest { Minutes = -5 });

        var words = told!["arena"].Split(' ');
        Assert.Equal(["add", "-300"], words[..2]);
        Assert.InRange(int.Parse(words[2]), 45 * 60 - 5, 45 * 60);
    }

    [Fact]
    public async Task PauseAndResume_ReachTheDuel_OnceForBothPlayers()
    {
        var session = GivenSession(SessionStatus.Open);
        GivenDuel(session);

        await _sut.PauseAsync(_teacherId, session.Id);
        await _labs.Received(1).TellRoomsAsync(Told("arena", "pause"));

        await _sut.ResumeAsync(_teacherId, session.Id);
        await _labs.Received(1).TellRoomsAsync(Told("arena", "resume"));
    }

    [Fact]
    public async Task PauseAsync_RoomForOnePlayer_IsNotTold()
    {
        var session = GivenSession(SessionStatus.Open);
        GivenLab(session, _ana).Room = _room;

        await _sut.PauseAsync(_teacherId, session.Id);

        await _labs.DidNotReceiveWithAnyArgs().TellRoomsAsync(default!);
    }

    [Fact]
    public async Task ExtendAsync_Everyone_TheDuelGetsTheMinutesAndTheNewEndOfTheLab()
    {
        var session = GivenSession(SessionStatus.Open);
        GivenDuel(session);
        IReadOnlyDictionary<string, string>? told = null;
        await _labs.TellRoomsAsync(Arg.Do<IReadOnlyDictionary<string, string>>(t => told = t));

        await _sut.ExtendAsync(_teacherId, session.Id, new ExtendRequest { Minutes = 5 });

        var words = told!["arena"].Split(' ');
        Assert.Equal(["add", "300"], words[..2]);
        Assert.InRange(int.Parse(words[2]), 55 * 60 - 5, 55 * 60);
    }

    [Fact]
    public async Task ExtendAsync_OnePlayer_TheDuelWaitsUntilTheRivalHasTheTimeToo()
    {
        var session = GivenSession(SessionStatus.Open);
        GivenDuel(session);

        await _sut.ExtendAsync(_teacherId, session.Id, new ExtendRequest { Minutes = 5, StudentId = _ana.Id });
        await _labs.DidNotReceiveWithAnyArgs().TellRoomsAsync(default!);

        await _sut.ExtendAsync(_teacherId, session.Id, new ExtendRequest { Minutes = 5, StudentId = _dan.Id });
        await _labs.Received(1).TellRoomsAsync(Arg.Is<IReadOnlyDictionary<string, string>>(t => t["arena"].StartsWith("add 300 ")));
    }

    [Fact]
    public async Task ExtendAsync_WhilePaused_CountsTheLabTimeFromThePause()
    {
        var session = GivenSession(SessionStatus.Paused);
        session.PausedAt = DateTime.UtcNow.AddMinutes(-10);
        GivenDuel(session);
        IReadOnlyDictionary<string, string>? told = null;
        await _labs.TellRoomsAsync(Arg.Do<IReadOnlyDictionary<string, string>>(t => told = t));

        await _sut.ExtendAsync(_teacherId, session.Id, new ExtendRequest { Minutes = 5 });

        // 55 minutes until the end, and the 10 of the pause so far, which are given back later.
        Assert.InRange(int.Parse(told!["arena"].Split(' ')[2]), 65 * 60 - 5, 65 * 60);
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
    public async Task Board_TellsWhenEachFlagWasFound_AndWhenTheStudentStarted()
    {
        var session = GivenSession(SessionStatus.Open);
        var start = DateTime.UtcNow;
        _sessions.GetCapturesAsync(session.Id).Returns([Capture(_ana, 2, start.AddMinutes(9)), Capture(_ana, 0, start.AddMinutes(5))]);
        _sessions.GetEventsAsync(session.Id, Arg.Any<Guid?>()).Returns([
            Event(session, _ana, SessionEventType.LabStarted, start.AddMinutes(1)),
            Event(session, _ana, SessionEventType.LabStarted, start.AddMinutes(7))]);

        var board = await _sut.GetBoardAsync(_teacherId, session.Id);

        Assert.Equal(["Flag 0", "Flag 1", "Flag 2"], board.Rooms.Single().Flags);
        var ana = board.Students.Single(s => s.StudentId == _ana.Id);
        Assert.Equal([new FoundFlag(0, 0, start.AddMinutes(5)), new FoundFlag(0, 2, start.AddMinutes(9))], ana.Found);
        Assert.Equal(start.AddMinutes(1), ana.StartedAt);
        var dan = board.Students.Single(s => s.StudentId == _dan.Id);
        Assert.Empty(dan.Found);
        Assert.Null(dan.StartedAt);
    }

    [Fact]
    public async Task Board_TellsHowLongEachLabRan_AndWhatWasSentInIt()
    {
        var session = GivenSession(SessionStatus.Open);
        var start = DateTime.UtcNow.AddMinutes(-30);
        GivenLab(session, _ana);
        _sessions.GetEventsAsync(session.Id, Arg.Any<Guid?>()).Returns([
            RoomEvent(session, _ana, SessionEventType.LabStarted, start),
            RoomEvent(session, _ana, SessionEventType.WrongFlag, start.AddMinutes(3)),
            RoomEvent(session, _ana, SessionEventType.LabStopped, start.AddMinutes(8)),
            RoomEvent(session, _ana, SessionEventType.LabStarted, start.AddMinutes(10)),
            RoomEvent(session, _ana, SessionEventType.ForeignFlag, start.AddMinutes(12), "Rus Dan")]);

        var visits = await VisitsOfAsync(session, _ana);

        Assert.Equal(2, visits.Count);
        Assert.Equal((0, start, start.AddMinutes(8)), (visits[0].Room, visits[0].StartedAt, visits[0].EndedAt));
        Assert.Equal([start.AddMinutes(3)], visits[0].WrongAt);
        Assert.Null(visits[1].EndedAt);
        Assert.Equal([new CopiedFlag(start.AddMinutes(12), "Rus Dan")], visits[1].Copied);
        Assert.Empty(await VisitsOfAsync(session, _dan));
    }

    [Fact]
    public async Task Board_TellsWhenAStudentSignedInOnAnotherDevice()
    {
        var session = GivenSession(SessionStatus.Open);
        var at = DateTime.UtcNow.AddMinutes(-5);
        _sessions.GetEventsAsync(session.Id, Arg.Any<Guid?>()).Returns([Event(session, _ana, SessionEventType.OtherDevice, at)]);

        var board = await _sut.GetBoardAsync(_teacherId, session.Id);

        Assert.Equal([at], board.Students.Single(s => s.StudentId == _ana.Id).OtherDevicesAt);
        Assert.Empty(board.Students.Single(s => s.StudentId == _dan.Id).OtherDevicesAt);
    }

    [Fact]
    public async Task Board_LabWithoutAStopInTheLog_EndsWithTheLastThingKnown()
    {
        var session = GivenSession(SessionStatus.Open);
        var start = DateTime.UtcNow.AddMinutes(-30);
        _sessions.GetEventsAsync(session.Id, Arg.Any<Guid?>()).Returns([
            RoomEvent(session, _ana, SessionEventType.LabStarted, start),
            RoomEvent(session, _ana, SessionEventType.WrongFlag, start.AddMinutes(4))]);

        Assert.Equal(start.AddMinutes(4), (await VisitsOfAsync(session, _ana)).Single().EndedAt);
    }

    [Fact]
    public async Task GetAllAsync_CountsWhoSolvedEachRoom()
    {
        var session = GivenSession(SessionStatus.Closed);
        var untouched = new Room { Slug = "x", Title = "X", Description = "d", Points = 10, Image = "i", ContainerPort = 80, IsPublished = true };
        session.Rooms.Add(new SessionRoom { SessionId = session.Id, RoomId = untouched.Id, Room = untouched, Order = 1 });
        _sessions.GetByTeacherAsync(_teacherId).Returns([session]);
        _sessions.CountSolvesAsync(_teacherId).Returns([new RoomSolves(session.Id, _room.Id, 2)]);

        var summary = Assert.Single(await _sut.GetAllAsync(_teacherId));

        Assert.Equal(2, summary.StudentCount);
        Assert.Equal([2, 0], summary.Solved);
    }

    [Fact]
    public async Task Student_SeesWhichRoomsTheyTried()
    {
        var session = GivenSession(SessionStatus.Open);
        _sessions.GetForStudentAsync(_ana.Id, session.Id).Returns(session);
        Assert.False((await _sut.GetForStudentAsync(_ana.Id, session.Id)).Rooms.Single().Tried);

        _sessions.GetTriedRoomsAsync(_ana.Id).Returns([new TriedRoom(session.Id, _room.Id)]);
        Assert.True((await _sut.GetForStudentAsync(_ana.Id, session.Id)).Rooms.Single().Tried);
    }

    [Fact]
    public async Task Board_TellsWhenTheLabStops_OnlyOnceItsRoomIsSolved()
    {
        var session = GivenSession(SessionStatus.Open);
        var lab = GivenLab(session, _ana);
        var now = DateTime.UtcNow;

        _sessions.GetCapturesAsync(session.Id).Returns([Capture(_ana, 0, now), Capture(_ana, 1, now)]);
        Assert.Null(await LabStopsAtAsync());

        _sessions.GetCapturesAsync(session.Id).Returns([Capture(_ana, 0, now), Capture(_ana, 1, now), Capture(_ana, 2, now)]);
        Assert.Equal(lab.ExpiresAt, await LabStopsAtAsync());

        async Task<DateTime?> LabStopsAtAsync() =>
            (await _sut.GetBoardAsync(_teacherId, session.Id)).Students.Single(s => s.StudentId == _ana.Id).LabStopsAt;
    }

    [Fact]
    public async Task SendHintAsync_SavesTheMessageAndSendsItToTheClass()
    {
        var session = GivenSession(SessionStatus.Open);

        await _sut.SendHintAsync(_teacherId, session.Id, "  Look at the cookies.  ");

        var hint = Assert.Single(session.Hints);
        Assert.Equal("Look at the cookies.", hint.Text);
        await _notifier.Received(1).MessageAsync(session, hint);
    }

    [Theory]
    [InlineData(SessionStatus.Draft)]
    [InlineData(SessionStatus.Closed)]
    public async Task SendHintAsync_SessionNotRunning_DoesNotInterruptTheClass(SessionStatus status)
    {
        var session = GivenSession(status);

        await _sut.SendHintAsync(_teacherId, session.Id, "Later.");

        await _notifier.DidNotReceive().MessageAsync(Arg.Any<Session>(), Arg.Any<SessionHint>());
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

    [Fact]
    public async Task Student_DoesNotGetTheTopicOfARoom()
    {
        var session = GivenSession(SessionStatus.Open);
        _room.Topic = "SQL injection";
        _sessions.GetForStudentAsync(_ana.Id, session.Id).Returns(session);

        Assert.Null((await _sut.GetRoomForStudentAsync(_ana.Id, session.Id, "web")).Room.Topic);
    }

    [Fact]
    public async Task HiddenFlags_AStudentGetsOnlyTheOnesTheyFound_AndHowManyThereAre()
    {
        var session = GivenSession(SessionStatus.Open);
        _room.HiddenFlags = true;
        _room.Flags = [NewFlag("reviews", "Stored XSS", 0), NewFlag("login", "SQL injection", 1), NewFlag("backup", "Old backup", 2)];
        _sessions.GetForStudentAsync(_ana.Id, session.Id).Returns(session);
        _sessions.GetCapturesAsync(session.Id).Returns([
            new FlagCapture { UserId = _ana.Id, RoomFlagId = _room.Flags[1].Id, SessionId = session.Id },
            new FlagCapture { UserId = _dan.Id, RoomFlagId = _room.Flags[2].Id, SessionId = session.Id }
        ]);

        var result = await _sut.GetRoomForStudentAsync(_ana.Id, session.Id, "web");

        Assert.True(result.Room.HiddenFlags);
        Assert.Equal(["login"], result.Room.Flags.Select(f => f.Key));
        Assert.Equal(3, result.Progress.TotalFlags);

        RoomFlag NewFlag(string key, string title, int order) => new() { RoomId = _room.Id, Key = key, Title = title, Hint = "", Order = order };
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
            UserId = student.Id, ContainerId = "c", Image = "i", RoomId = _room.Id, SessionId = session.Id, ExpiresAt = DateTime.UtcNow.AddMinutes(40),
            LifetimeEndsAt = DateTime.UtcNow.AddMinutes(60)
        };
        _sessions.GetRunningLabsAsync(session.Id).Returns([lab]);
        return lab;
    }

    private void GivenDuel(Session session)
    {
        var room = new Room
        {
            Slug = "duel", Title = "Duel", Description = "d", Points = 40, Image = "i", ContainerPort = 80, IsPublished = true, Players = 2
        };
        _sessions.GetRunningLabsAsync(session.Id).Returns(new[] { _ana, _dan }.Select(student => new LabInstance
        {
            UserId = student.Id, ContainerId = "arena", Image = "i", RoomId = room.Id, Room = room, SessionId = session.Id,
            CreatedAt = DateTime.UtcNow, ExpiresAt = session.EndsAt!.Value, LifetimeEndsAt = DateTime.UtcNow.AddMinutes(60)
        }).ToList());
    }

    private SessionRequest GivenRequest(int rooms, int minutes)
    {
        var group = new Group { Name = "10A", ClassCode = "ABC", TeacherId = _teacherId };
        _groups.GetAsync(_teacherId, group.Id).Returns(group);
        _rooms.GetPublishedBySlugAsync(Arg.Any<string>(), _teacherId).Returns(_ => _room);
        return new SessionRequest
        {
            GroupId = group.Id, Name = "Lesson", DurationMinutes = minutes,
            Rooms = Enumerable.Range(1, rooms).Select(i => $"room-{i}").ToList()
        };
    }

    private static IReadOnlyDictionary<string, string> Told(string containerId, string line) =>
        Arg.Is<IReadOnlyDictionary<string, string>>(t => t.Count == 1 && t[containerId] == line);

    private FlagCapture Capture(User student, int flag, DateTime at) =>
        new() { UserId = student.Id, RoomFlagId = _room.Flags[flag].Id, CapturedAt = at };

    private static SessionEvent Event(Session session, User student, SessionEventType type, DateTime at) =>
        new() { SessionId = session.Id, StudentId = student.Id, Type = type, At = at };

    private SessionEvent RoomEvent(Session session, User student, SessionEventType type, DateTime at, string? detail = null)
    {
        var entry = Event(session, student, type, at);
        entry.RoomId = _room.Id;
        entry.Detail = detail;
        return entry;
    }

    private async Task<List<RoomVisit>> VisitsOfAsync(Session session, User student) =>
        (await _sut.GetBoardAsync(_teacherId, session.Id)).Students.Single(s => s.StudentId == student.Id).Visits;

    private static User Student(string name) => new()
    {
        FullName = name, Username = name, NormalizedUsername = name, PasswordHash = "x", Role = UserRole.Student
    };
}
