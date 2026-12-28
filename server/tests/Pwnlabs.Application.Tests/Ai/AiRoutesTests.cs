using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Labs;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Tests.Ai;

public class AiRoutesTests
{
    private readonly LabOptions _options = new() { AiBaseUrl = "http://ollama:11434", AiModel = "usual" };
    private readonly Guid _teacher = Guid.NewGuid();
    private readonly Guid _student = Guid.NewGuid();
    private readonly Guid _session = Guid.NewGuid();

    [Fact]
    public async Task ModelOfThisServer_IsAskedDirectly() =>
        Assert.Equal(new LabAi("http://ollama:11434", "m"), await AskAsync(new ChosenModel("m")));

    [Fact]
    public async Task Key_AndAnotherComputer_GoThroughPwnlabs()
    {
        var key = await AskAsync(new ChosenModel("m", WithKey: true));
        var ticket = AiParts.TicketOf(key.BaseUrl);
        Assert.Equal((_teacher, _student, _session, "m", true), (ticket.TeacherId, ticket.Players.Single(), ticket.SessionId, ticket.Model, ticket.WithKey));

        var elsewhere = await AskAsync(new ChosenModel("m"), "http://big-pc:11434");
        Assert.False(AiParts.TicketOf(elsewhere.BaseUrl).WithKey);
        Assert.DoesNotContain("big-pc", elsewhere.BaseUrl);
    }

    [Fact]
    public async Task ServerWithoutAnAi_StillAnswersWithAKey()
    {
        _options.AiBaseUrl = "";
        await Assert.ThrowsAsync<ConflictException>(() => AskAsync(new ChosenModel("m")));
        Assert.StartsWith(AiParts.Door, (await AskAsync(new ChosenModel("m", WithKey: true))).BaseUrl);
    }

    [Fact]
    public async Task HasModel_NeedsAnAiAndAName()
    {
        var room = new Room { Slug = "r", Title = "R", Description = "d", Image = "i" };
        Assert.True(await AiParts.Routes(_options).HasModelAsync(room));
        _options.AiModel = "";
        Assert.False(await AiParts.Routes(_options).HasModelAsync(room));
        (_options.AiModel, _options.AiBaseUrl) = ("usual", "");
        Assert.False(await AiParts.Routes(_options).HasModelAsync(room));
        Assert.True(await AiParts.Routes(_options, "http://big-pc:11434").HasModelAsync(room));
    }

    private Task<LabAi> AskAsync(ChosenModel model, string? elsewhere = null) => AiParts.Routes(_options, elsewhere).GetAsync(model, _teacher, [_student], _session);
}
