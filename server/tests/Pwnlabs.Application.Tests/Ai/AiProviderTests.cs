using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Server;
using Pwnlabs.Domain.Enums;
using Pwnlabs.Infrastructure.Ai;

namespace Pwnlabs.Application.Tests.Ai;

public sealed class AiProviderTests : IDisposable
{
    private const string Hello = """{"choices":[{"finish_reason":"stop","message":{"content":"hello"}}]}""";

    private readonly FakeAi _company = new();
    private readonly AiProvider _sut = new(NullLogger<AiProvider>.Instance);

    [Fact]
    public async Task Models_OfACompany_LeavesOutWhatCannotTalk()
    {
        _company.Then(200, """{"data":[{"id":"small-1"},{"id":"models/flash"},{"id":"text-embedding-3"}]}""");
        var models = await _sut.GetModelsAsync(Company(), default);
        Assert.Equal([new InstalledModel("small-1", 0), new("flash", 0), new("text-embedding-3", 0, CanChat: false)], models);
        Assert.Equal(("/v1/models", "Bearer secret"), (_company.Asked[0].Path, _company.Asked[0].Key));
    }

    [Fact]
    public async Task Models_OfOllama_KnowTheirSize()
    {
        _company.Then(200, """{"models":[{"name":"a:9b","size":6291456000},{"name":"e","size":0,"capabilities":["embedding"]}]}""");
        Assert.Equal([new("a:9b", 6000), new("e", 0, CanChat: false)], await _sut.GetModelsAsync(new AiSource(AiFormat.Ollama, _company.Address, null, false), default));
        Assert.Equal(("/api/tags", null), (_company.Asked[0].Path, _company.Asked[0].Key));
    }

    [Theory]
    [InlineData(401, "{}", "The key is not accepted")]
    [InlineData(404, "{}", "There is no list of models")]
    [InlineData(500, "{}", "Nothing answers")]
    [InlineData(302, "{}", "Nothing answers")]
    [InlineData(200, "<html>", "not an API")]
    [InlineData(200, "[]", "not an API")]
    [InlineData(200, """{"error":"Unexpected endpoint"}""", "not an API")]
    public async Task Models_ThatCannotBeRead_SayWhatToDo(int status, string body, string reason)
    {
        _company.Then(status, body);
        Assert.Contains(reason, (await Assert.ThrowsAnyAsync<ConflictException>(() => _sut.GetModelsAsync(Company(), default))).Message);
    }

    [Fact]
    public async Task ThisNetwork_IsClosedForWhatATeacherTyped()
    {
        var error = await Assert.ThrowsAsync<ConflictException>(() => _sut.GetModelsAsync(Company() with { OnInternet = true }, default));
        Assert.Contains("not on the internet", error.Message);
        await Assert.ThrowsAsync<AiUnavailableException>(() => _sut.ChatAsync(Company() with { OnInternet = true }, Question(), default));
        Assert.Empty(_company.Asked);
    }

    [Fact]
    public async Task Chat_LearnsWhatTheModelRefuses_AndRemembersIt()
    {
        _company.Then(400, """{"error":{"message":"Use max_completion_tokens instead of max_tokens"}}""").Then(400, "temperature is not supported").Then(200, Hello).Then(200, Hello);
        Assert.Equal("hello", (await _sut.ChatAsync(Company(), Question(), default))["content"]!.ToString());
        await _sut.ChatAsync(Company(), Question(), default);
        Assert.Equal(4, _company.Asked.Count);
        Assert.Equal("""{"model":"m","messages":[],"max_completion_tokens":1324}""", _company.Asked[3].Body);
    }

    [Fact]
    public async Task Chat_SaysHowLongTheQuestionIs()
    {
        // Small servers, like one somebody wrote for a school, do not read a body without a length.
        _company.Then(200, Hello);
        await _sut.ChatAsync(Company(), Question(), default);
        Assert.Equal(_company.Asked[0].Body.Length, _company.LastLength);
    }

    [Fact]
    public async Task Chat_ThatOnlyThought_GetsMoreRoom()
    {
        _company.Then(200, """{"choices":[{"finish_reason":"length","message":{"content":""}}]}""").Then(200, Hello);
        Assert.Equal("hello", (await _sut.ChatAsync(Company(), Question(), default))["content"]!.ToString());
        Assert.Contains("\"max_tokens\":8492", _company.Asked[1].Body);
    }

    [Fact]
    public async Task Chat_WhenTheCompanyIsBusy_TriesAgain()
    {
        _company.Then(429, "{}", "Retry-After: 0").Then(200, Hello);
        Assert.Equal("hello", (await _sut.ChatAsync(Company(), Question(), default))["content"]!.ToString());
    }

    [Fact]
    public async Task Chat_ThatIsRefused_NeverShowsTheKey()
    {
        _company.Then(401, "secret is not a key");
        var error = await Assert.ThrowsAsync<AiUnavailableException>(() => _sut.ChatAsync(Company(), Question(), default));
        Assert.Contains("401", error.Message);
        Assert.DoesNotContain("secret", error.Message);
        Assert.Single(_company.Asked);
    }

    [Fact]
    public async Task Chat_WithOllama_PassesTheQuestionOn()
    {
        _company.Then(200, """{"message":{"role":"assistant","content":"hi"},"done":true}""");
        var answer = await _sut.ChatAsync(new AiSource(AiFormat.Ollama, _company.Address, null, false), Question(), default);
        Assert.Equal(("hi", "/api/chat", Question().ToJsonString()), (answer["content"]!.ToString(), _company.Asked[0].Path, _company.Asked[0].Body));
    }

    private AiSource Company() => new(AiFormat.OpenAi, _company.Address + "/v1", "secret", OnInternet: false);
    private static JsonObject Question() => new() { ["model"] = "m", ["messages"] = new JsonArray(), ["options"] = new JsonObject { ["temperature"] = 0, ["num_predict"] = 300 } };

    public void Dispose()
    {
        _company.Dispose();
        _sut.Dispose();
    }
}
