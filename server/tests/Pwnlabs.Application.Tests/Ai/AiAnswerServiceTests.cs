using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Labs;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Tests.Ai;

public class AiAnswerServiceTests
{
    private readonly IAiRepository _repository = Substitute.For<IAiRepository>();
    private readonly IAiProvider _provider = Substitute.For<IAiProvider>();
    private readonly ISessionNotifier _notifier = Substitute.For<ISessionNotifier>();
    private readonly Dictionary<(Guid?, Guid), int> _used = [];
    private readonly Guid _teacher = Guid.NewGuid();
    private readonly Guid _ana = Guid.NewGuid();
    private readonly Guid _dan = Guid.NewGuid();
    private readonly Guid _session = Guid.NewGuid();
    private readonly AiAnswerService _sut;

    public AiAnswerServiceTests()
    {
        _repository.GetKeyAsync(_teacher).Returns(new TeacherAiKey
        {
            TeacherId = _teacher, Address = "https://company.example/v1", LockedKey = AiParts.Box.Lock("secret", AiSecrets.Key), KeyEnding = "cret", Model = "new", AnswersEach = 2
        });
        _repository.GetSessionAsync(_session).Returns(new AiSession(SessionStatus.Open, null));
        _repository.CountAsync(Arg.Any<Guid>(), Arg.Any<Guid>()).Returns(call => _used.GetValueOrDefault((call.ArgAt<Guid>(0), call.ArgAt<Guid>(1))));
        _repository.AddUseAsync(_teacher, Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<int>()).Returns(call =>
        {
            var who = (call.ArgAt<Guid?>(2), call.ArgAt<Guid>(1));
            _used[who] = _used.GetValueOrDefault(who) + call.ArgAt<int>(3);
            return Task.CompletedTask;
        });
        _provider.ChatAsync(Arg.Any<AiSource>(), Arg.Any<JsonObject>(), Arg.Any<CancellationToken>()).Returns(_ => new JsonObject { ["content"] = "hi" });
        _sut = new AiAnswerService(AiParts.Box, _repository, AiParts.Server(new LabOptions(), "http://big-pc:11434"), _provider, _notifier, NullLogger<AiAnswerService>.Instance);
    }

    [Fact]
    public async Task Key_AnswersWithTheModelOfTheTicket()
    {
        var reply = await AskAsync(Ticket());
        Assert.Equal((200, "hi"), (reply.Status, reply.Body["message"]!["content"]!.ToString()));
        await _provider.Received(1).ChatAsync(new AiSource(AiFormat.OpenAi, "https://company.example/v1", "secret", OnInternet: true),
            Arg.Is<JsonObject>(q => q["model"]!.ToString() == "small"), Arg.Any<CancellationToken>());
        await _notifier.Received(1).AnswersAsync(_ana, _session, new AiAnswers(1, 2));
    }

    [Fact]
    public async Task Limit_StopsOneStudentAndNotTheOthers()
    {
        Assert.Equal((200, 200, 429), ((await AskAsync(Ticket())).Status, (await AskAsync(Ticket())).Status, (await AskAsync(Ticket())).Status));
        Assert.Equal(200, (await AskAsync(Ticket(_dan))).Status);
        Assert.Equal(2, _used[(_session, _ana)]);

        _repository.GetSessionAsync(_session).Returns(new AiSession(SessionStatus.Open, 3));
        Assert.Equal((200, 429), ((await AskAsync(Ticket())).Status, (await AskAsync(Ticket())).Status));
    }

    [Fact]
    public async Task QuestionsAtTheSameMoment_DoNotPassTheLimit()
    {
        _repository.CountAsync(Arg.Any<Guid>(), Arg.Any<Guid>()).Returns(async call =>
        {
            var used = _used.GetValueOrDefault((call.ArgAt<Guid>(0), call.ArgAt<Guid>(1)));
            await Task.Delay(5);
            return used;
        });
        var replies = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => AskAsync(Ticket())));
        Assert.Equal(2, replies.Count(r => r.Status == 200));
    }

    [Fact]
    public async Task Duel_TheOneWithMoreAnswersLeftPays()
    {
        var both = new AiTicket(_teacher, [_ana, _dan], _session, "small", true);
        for (var i = 0; i < 4; i++) Assert.Equal(200, (await AskAsync(both)).Status);
        Assert.Equal((2, 2, 429), (_used[(_session, _ana)], _used[(_session, _dan)], (await AskAsync(both)).Status));
    }

    [Fact]
    public async Task NoAnswer_IsNotCounted()
    {
        _provider.ChatAsync(Arg.Any<AiSource>(), Arg.Any<JsonObject>(), Arg.Any<CancellationToken>()).ThrowsAsync(new AiUnavailableException("company.example answered 500"));
        var reply = await AskAsync(Ticket());
        Assert.Equal((503, 0), (reply.Status, _used[(_session, _ana)]));
        Assert.DoesNotContain("company", reply.Body.ToJsonString());
        await _notifier.Received().AnswersAsync(_ana, _session, new AiAnswers(0, 2));
    }

    [Theory]
    [InlineData(SessionStatus.Paused)]
    [InlineData(SessionStatus.Closed)]
    public async Task SessionThatIsNotOpen_GetsNoAnswers(SessionStatus status)
    {
        _repository.GetSessionAsync(_session).Returns(new AiSession(status, null));
        Assert.Equal(403, (await AskAsync(Ticket())).Status);
        await _provider.DidNotReceiveWithAnyArgs().ChatAsync(default!, default!, default);
    }

    [Fact]
    public async Task TeacherWhoTriesARoom_HasNoLimit()
    {
        for (var i = 0; i < 5; i++) Assert.Equal(200, (await AskAsync(new AiTicket(_teacher, [_teacher], null, "small", true))).Status);
        Assert.Equal(5, _used[(null, _teacher)]);
        await _notifier.DidNotReceiveWithAnyArgs().AnswersAsync(default, default, default!);
    }

    [Fact]
    public async Task KeyThatWasRemovedOrCannotBeOpened_GivesNoAnswer()
    {
        _repository.GetKeyAsync(_teacher).Returns((TeacherAiKey?)null);
        Assert.Equal(503, (await AskAsync(Ticket())).Status);
        _repository.GetKeyAsync(_teacher).Returns(new TeacherAiKey { TeacherId = _teacher, Address = "https://x", LockedKey = "of another server", KeyEnding = "", Model = "m" });
        Assert.Equal(503, (await AskAsync(Ticket())).Status);
        Assert.Empty(_used);
    }

    [Fact]
    public async Task AnotherComputer_IsNotCounted()
    {
        Assert.Equal(200, (await AskAsync(new AiTicket(_teacher, [_ana], _session, "big", false))).Status);
        await _provider.Received(1).ChatAsync(Arg.Is<AiSource>(s => s.Address == "http://big-pc:11434" && !s.OnInternet), Arg.Any<JsonObject>(), Arg.Any<CancellationToken>());
        Assert.Empty(_used);
    }

    [Fact]
    public async Task Question_KeepsOnlyWhatRoomsNeed()
    {
        JsonObject? asked = null;
        _provider.ChatAsync(Arg.Any<AiSource>(), Arg.Do<JsonObject>(q => asked = q), Arg.Any<CancellationToken>()).Returns(new JsonObject());
        await AskAsync(Ticket(), """{"model":"the-most-expensive","messages":[{"role":"user","content":"x"}],"stream":true,"raw":1,"options":{"num_predict":1e9,"temperature":"hot","num_ctx":6144}}""");
        Assert.Equal("""{"model":"small","messages":[{"role":"user","content":"x"}],"stream":false,"think":false,"keep_alive":"15m","options":{"temperature":0,"num_ctx":6144,"num_predict":1024}}""", asked!.ToJsonString());
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"messages":[]}""")]
    [InlineData("""{"messages":["x"]}""")]
    [InlineData("null")]
    public async Task SomethingElse_IsRefused(string question)
    {
        Assert.Equal(400, (await AskAsync(Ticket(), question)).Status);
        Assert.Empty(_used);
    }

    [Fact]
    public async Task WithoutATicket_NobodyAnswers() => Assert.Equal(404, (await _sut.AnswerAsync("abc", JsonNode.Parse("{}"), default)).Status);

    private AiTicket Ticket(Guid? student = null) => new(_teacher, [student ?? _ana], _session, "small", true);

    private Task<AiReply> AskAsync(AiTicket ticket, string question = """{"messages":[{"role":"user","content":"hello"}]}""") =>
        _sut.AnswerAsync(ticket.Lock(AiParts.Box), JsonNode.Parse(question), default);
}
