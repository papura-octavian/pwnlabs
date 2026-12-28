using Microsoft.Extensions.Options;
using NSubstitute;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Server;
using Pwnlabs.Application.Sessions;
using Pwnlabs.Application.Tests.Ai;
using Pwnlabs.Application.Tests.Server;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Tests.Sessions;

public class SessionCheckServiceTests
{
    private static readonly DateTime Noon = new(2027, 3, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly ISessionRepository _sessions = Substitute.For<ISessionRepository>();
    private readonly IRoomRepository _rooms = Substitute.For<IRoomRepository>();
    private readonly ILabOrchestrator _orchestrator = Substitute.For<ILabOrchestrator>();
    private readonly IServerHardware _hardware = Substitute.For<IServerHardware>();
    private readonly IAiModels _ollama = Substitute.For<IAiModels>();
    private readonly IAiRepository _keys = Substitute.For<IAiRepository>();
    private readonly Guid _teacher = Guid.NewGuid();
    private readonly List<Session> _others = [];

    public SessionCheckServiceTests()
    {
        _orchestrator.ImageExistsAsync(Arg.Any<string>()).Returns(true);
        _sessions.GetOthersAtWorkAsync(Arg.Any<Guid>()).Returns(_others);
        _hardware.GetAsync().Returns(new ServerHardware(32_000, new GraphicsCard("card", 8000)));
        _ollama.GetAsync(Arg.Any<CancellationToken>()).Returns([new("nine:9b", 6000), new("four:4b", 3000)]);
    }

    [Fact]
    public async Task AloneOnTheServer_TheHeaviestRoomCounts()
    {
        var check = await CheckAsync(ClassOf(20, rooms: [RoomOf(50), RoomOf(100)]), memoryMb: 2000);
        Assert.Equal((20, 20, 2000L, 2000L), (check.StudentCount, check.Fits, check.NeededMb, check.MemoryMb));
        Assert.Equal((null, null, null), (check.Limit, check.Others, check.Ai));
    }

    [Fact]
    public async Task MoreLabsEach_TheHeaviestRoomsCountTogether()
    {
        var session = ClassOf(20, kali: true, rooms: [RoomOf(50, "Small"), RoomOf(100, "Big"), RoomOf(70, "Middle")]);
        var check = await CheckAsync(session, labsEach: 2);
        Assert.Equal((20, 20 * (170 + 1000L)), (check.Fits, check.NeededMb));
        Assert.Equal(["Big", "Middle"], check.Worst.Rooms);
        Assert.Equal((20 * 170L, 20 * 1000L), (check.Worst.LabsMb, check.Worst.DesktopsMb));

        Assert.Equal((15, "Labs"), await FitsAsync(session, labs: 31, labsEach: 2));
    }

    [Fact]
    public async Task MoreLabsEachThanRooms_OnlyTheRoomsCount()
    {
        Assert.Equal((20, null), await FitsAsync(ClassOf(20), labs: 20, labsEach: 3));
        Assert.Equal(20 * 100, (await CheckAsync(ClassOf(20), labsEach: 3)).NeededMb);
    }

    [Fact]
    public async Task NotEnoughMemory_SaysHowManyFitAndIfKaliIsTheReason()
    {
        // 100 MB for the lab and 1000 for Kali.
        var check = await CheckAsync(ClassOf(20, kali: true), memoryMb: 5500);
        Assert.Equal((5, "Memory", true, 22_000L), (check.Fits, check.Limit, check.FitsWithoutKali, check.NeededMb));

        Assert.False((await CheckAsync(ClassOf(20, kali: true), memoryMb: 1000)).FitsWithoutKali);
        Assert.False((await CheckAsync(ClassOf(20), memoryMb: 1000)).FitsWithoutKali);
    }

    [Fact]
    public async Task TheLimitsOfTheOwner_CountToo()
    {
        var labs = await CheckAsync(ClassOf(20), labs: 12);
        Assert.Equal((12, "Labs", 12), (labs.Fits, labs.Limit, labs.LimitCount));

        var kali = await CheckAsync(ClassOf(20, kali: true), desktops: 7);
        Assert.Equal((7, "Desktops", 7), (kali.Fits, kali.Limit, kali.LimitCount));
        // The whole class, not only the seven who may have a desktop: it stands next to how many fit.
        Assert.Equal(20 * (100 + 1000), kali.NeededMb);
    }

    [Fact]
    public async Task AnotherClass_CountsWhole_AndTheAnswerSaysWhenItHelpsToWait()
    {
        _others.Add(ClassOf(10, endsAt: Noon.AddHours(2)));
        _others.Add(ClassOf(10, endsAt: Noon.AddHours(1)));

        var tight = await CheckAsync(ClassOf(20), memoryMb: 3000);
        Assert.Equal((10, new OtherClasses(2, 2000, Noon.AddHours(1))), (tight.Fits, tight.Others));

        var both = await CheckAsync(ClassOf(20), memoryMb: 4000);
        Assert.Equal((20, null, new OtherClasses(2, 2000, null)), (both.Fits, both.Limit, both.Others));

        // It is too large for this server, with or without them.
        Assert.Null((await CheckAsync(ClassOf(50), memoryMb: 4000)).Others!.FitsAfter);
        Assert.Equal(5, (await CheckAsync(ClassOf(20), labs: 25)).Fits);
    }

    [Fact]
    public async Task TimeGivenToOneStudent_MovesTheEndOfTheirClass()
    {
        var other = ClassOf(20, endsAt: Noon);
        other.Extensions.Add(new SessionExtension { SessionId = other.Id, StudentId = Guid.NewGuid(), Minutes = 15 });
        _others.Add(other);
        Assert.Equal(Noon.AddMinutes(15), (await CheckAsync(ClassOf(20), memoryMb: 2000)).Others!.FitsAfter);
    }

    [Fact]
    public async Task TooManyOthers_LeaveNoPlaceAndNoNegativeNumbers()
    {
        _others.Add(ClassOf(100, kali: true));
        Assert.Equal(0, (await CheckAsync(ClassOf(20, kali: true), memoryMb: 2000, labs: 10, desktops: 3)).Fits);
    }

    [Fact]
    public async Task RoomWithoutItsImage_IsNamed()
    {
        _orchestrator.ImageExistsAsync("gone").Returns(false);
        var room = RoomOf(10);
        (room.Title, room.Image) = ("Lost", "gone");
        Assert.Equal(["Lost"], (await CheckAsync(ClassOf(1, rooms: [room, RoomOf(10)]))).MissingRooms);
    }

    [Fact]
    public async Task AiModels_AreTheOnesEachTeacherChose()
    {
        var (locks, chat) = (AiRoom("Locks", "nine:9b"), AiRoom("Chat", "nine:9b"));
        _rooms.GetChosenModelAsync(_teacher, chat).Returns(new ChosenModel("four:4b"));
        _others.Add(ClassOf(5, rooms: [AiRoom("Theirs", "nine:9b")]));

        var ai = (await CheckAsync(ClassOf(5, rooms: [locks, chat, RoomOf(10)]))).Ai!;

        Assert.Equal((true, 6900L + 3450, 8000L), (ai.HasOllama, ai.NeededMb, ai.CardMb));
        Assert.Equal([("nine:9b", true, "Locks"), ("four:4b", true, "Chat")], ai.Models.Select(m => (m.Name, m.IsHere, string.Join(",", m.Rooms))));
    }

    [Fact]
    public async Task AiModelOfAnotherClass_HasNoRoomOfThisSession()
    {
        _others.Add(ClassOf(5, rooms: [AiRoom("Theirs", "four:4b")]));
        Assert.Null((await CheckAsync(ClassOf(5))).Ai);

        var ai = (await CheckAsync(ClassOf(5, rooms: [AiRoom("Locks", "nine:9b")]))).Ai!;
        Assert.Empty(ai.Models.Single(m => m.Name == "four:4b").Rooms);
    }

    [Fact]
    public async Task AiModels_WithoutOllama()
    {
        _ollama.GetAsync(Arg.Any<CancellationToken>()).Returns((List<InstalledModel>?)null);
        var ai = (await CheckAsync(ClassOf(5, rooms: [AiRoom("Locks", "strange:1b")]))).Ai!;
        Assert.False(ai.HasOllama);
        Assert.Equal((false, null), (ai.Models[0].IsHere, ai.Models[0].NeededMb));
    }

    [Fact]
    public async Task AiWithAKey_TakesNothingFromTheServer()
    {
        var (locks, chat) = (AiRoom("Locks", "nine:9b"), AiRoom("Chat", "nine:9b"));
        _rooms.GetChosenModelAsync(_teacher, chat).Returns(new ChosenModel("small", WithKey: true));
        var session = ClassOf(5, rooms: [locks, chat]);
        var ai = (await CheckAsync(session)).Ai!;
        Assert.Equal(["Locks"], ai.Models.Single().Rooms);
        Assert.Equal((false, "Chat", "small", 100), (ai.Key!.Works, ai.Key.Rooms.Single(), ai.Key.Models.Single(), ai.Key.AnswersEach));

        _keys.GetKeyAsync(_teacher).Returns(new TeacherAiKey { TeacherId = _teacher, Address = "https://x", LockedKey = AiParts.Box.Lock("k", AiSecrets.Key), KeyEnding = "", Model = "small", AnswersEach = 60 });
        Assert.Equal((true, 60), ((await CheckAsync(session)).Ai!.Key!.Works, (await CheckAsync(session)).Ai!.Key!.AnswersEach));
        session.AiAnswersEach = 200;
        Assert.Equal(200, (await CheckAsync(session)).Ai!.Key!.AnswersEach);

        session.Rooms.RemoveAt(0);
        Assert.Empty((await CheckAsync(session)).Ai!.Models);
    }

    [Fact]
    public async Task AiOnAnotherComputer_SaysNothingAboutTheCardOfThisOne()
    {
        _ollama.AreElsewhereAsync().Returns(true);
        var ai = (await CheckAsync(ClassOf(5, rooms: [AiRoom("Locks", "nine:9b")]))).Ai!;
        Assert.Equal((true, 0L, null), (ai.IsElsewhere, ai.NeededMb, ai.CardMb));
    }

    [Fact]
    public async Task CheckAi_LooksOnlyAtTheChosenRooms()
    {
        _rooms.GetPublishedAsync(_teacher).Returns([AiRoom("Locks", "nine:9b"), AiRoom("Chat", "four:4b"), RoomOf(10)]);
        Assert.Equal("nine:9b", (await Sut().CheckAiAsync(_teacher, ["locks", "room"], default))!.Models.Single().Name);
        Assert.Null(await Sut().CheckAiAsync(_teacher, ["room"], default));
    }

    [Fact]
    public async Task SessionOfAnotherTeacher_IsNotFound() =>
        await Assert.ThrowsAsync<NotFoundException>(() => Sut().CheckAsync(_teacher, Guid.NewGuid(), default));

    private async Task<(int, string?)> FitsAsync(Session session, int labs, int labsEach)
    {
        var check = await CheckAsync(session, labs: labs, labsEach: labsEach);
        return (check.Fits, check.Limit);
    }

    private async Task<ServerCheck> CheckAsync(Session session, long memoryMb = 1_000_000, int labs = 1000, int desktops = 1000, int labsEach = 1)
    {
        _sessions.GetAsync(_teacher, session.Id).Returns(session);
        return await Sut(memoryMb, labs, desktops, labsEach).CheckAsync(_teacher, session.Id, default);
    }

    private SessionCheckService Sut(long memoryMb = 1000, int labs = 10, int desktops = 10, int labsEach = 1) => new(_sessions, _rooms, _orchestrator,
        Capacity.Of(labs, desktops, memoryMb, labsEach: labsEach), _hardware, _ollama, _keys, AiParts.Box,
        Options.Create(new LabOptions { MemoryLimitMb = 128, AiModel = "nine:9b" }), Options.Create(new DesktopOptions { UsualMemoryMb = 1000 }));

    private static Session ClassOf(int students, bool kali = false, DateTime? endsAt = null, Room[]? rooms = null)
    {
        var group = new Group { Name = "g", ClassCode = "c", TeacherId = Guid.NewGuid() };
        for (var i = 0; i < students; i++) group.Students.Add(new User { Username = $"s{i}", NormalizedUsername = $"s{i}", PasswordHash = "h", Role = UserRole.Student });
        var session = new Session { GroupId = group.Id, Group = group, Name = "s", DurationMinutes = 50, HasDesktop = kali, EndsAt = endsAt };
        foreach (var room in rooms ?? [RoomOf(100)]) session.Rooms.Add(new SessionRoom { SessionId = session.Id, RoomId = room.Id, Room = room, Order = session.Rooms.Count });
        return session;
    }

    private static Room RoomOf(int memoryMb, string title = "Room") => new() { Slug = "room", Title = title, Description = "d", Image = "i", UsualMemoryMb = memoryMb };

    private static Room AiRoom(string title, string model) =>
        new() { Slug = title.ToLowerInvariant(), Title = title, Description = "d", Image = "i", UsualMemoryMb = 10, UsesAi = true, AiModel = model };
}
