using System.Text.Json.Nodes;
using Pwnlabs.Application.Ai;

namespace Pwnlabs.Application.Tests.Ai;

public class OpenAiFormatTests
{
    private static readonly OpenAiQuirks None = new();

    [Fact]
    public void Question_KeepsTheMessagesAndTheLimits()
    {
        var question = Ask("""
            {"model":"m","messages":[{"role":"system","content":"s"},{"role":"user","content":"hi"}],"tools":[],"stream":false,"options":{"temperature":0,"num_ctx":6144,"num_predict":300}}
            """);
        Assert.Equal("""{"model":"m","messages":[{"role":"system","content":"s"},{"role":"user","content":"hi"}],"max_tokens":1324,"temperature":0}""", question.ToJsonString());
    }

    [Fact]
    public void Question_EachResultOfATool_PointsToItsCall()
    {
        var question = Ask("""
            {"model":"m","tools":[{"type":"function","function":{"name":"read"}}],"messages":[
              {"role":"user","content":"go"},
              {"role":"assistant","content":"","tool_calls":[{"function":{"name":"read","arguments":{"id":"1"}}},{"function":{"name":"list"}}]},
              {"role":"tool","tool_name":"read","content":"one"},
              {"role":"tool","tool_name":"list","content":"two"},
              {"role":"assistant","tool_calls":[{"function":{"name":"read","arguments":{}}}]},
              {"role":"tool","content":"three"}]}
            """);

        var messages = question["messages"]!.AsArray();
        var calls = messages[1]!["tool_calls"]!.AsArray();
        Assert.Equal("""{"id":"1"}""", calls[0]!["function"]!["arguments"]!.GetValue<string>());
        Assert.Equal("{}", calls[1]!["function"]!["arguments"]!.GetValue<string>());
        Assert.Equal(calls.Select(c => c!["id"]!.ToString()).Append(messages[4]!["tool_calls"]![0]!["id"]!.ToString()),
            new[] { 2, 3, 5 }.Select(i => messages[i]!["tool_call_id"]!.ToString()));
        Assert.Single(question["tools"]!.AsArray());
    }

    [Fact]
    public void Answer_WithToolCalls_ReadsTheArguments()
    {
        var message = OpenAiFormat.ToOllamaMessage(JsonNode.Parse("""
            {"choices":[{"message":{"content":null,"tool_calls":[{"id":"x","function":{"name":"pay","arguments":"{\"sum\":5}"}},{"function":{"name":"bad","arguments":"{oops"}}]}}]}
            """))!;
        Assert.Equal("""{"role":"assistant","content":"","tool_calls":[{"function":{"name":"pay","arguments":{"sum":5}}},{"function":{"name":"bad","arguments":{}}}]}""", message.ToJsonString());
    }

    [Theory]
    [InlineData("""{"choices":[{"message":{"content":"hello"}}]}""", "hello")]
    [InlineData("""{"choices":[{"message":{"content":[{"type":"text","text":"a"},{"type":"text","text":"b"}]}}]}""", "ab")]
    [InlineData("""{"choices":[]}""", null)]
    [InlineData("""{"error":"x"}""", null)]
    [InlineData("[]", null)]
    public void Answer_ReadsTheText(string answer, string? text) =>
        Assert.Equal(text, OpenAiFormat.ToOllamaMessage(JsonNode.Parse(answer))?["content"]?.ToString());

    [Fact]
    public void Refusal_TeachesOneThingAtATime_AndEndsWhenNothingIsNew()
    {
        const string limit = "Unsupported parameter: 'max_tokens'. Use 'max_completion_tokens' instead.";
        var learned = None.After(limit)!.After("temperature does not support 0")!;
        Assert.Null(learned.After(limit));
        Assert.Null(None.After("your account has no money"));

        var question = Ask("""{"model":"m","messages":[],"options":{"temperature":0,"num_predict":10}}""", learned);
        Assert.Equal("""{"model":"m","messages":[],"max_completion_tokens":1034}""", question.ToJsonString());
    }

    [Theory]
    [InlineData("""{"choices":[{"finish_reason":"length","message":{"content":""}}]}""", true)]
    [InlineData("""{"choices":[{"finish_reason":"length","message":{"content":"half a sen"}}]}""", false)]
    [InlineData("""{"choices":[{"finish_reason":"stop","message":{"content":""}}]}""", false)]
    public void CutOff_OnlyWhenNothingWasSaid(string answer, bool cut) => Assert.Equal(cut, OpenAiFormat.WasCutOff(JsonNode.Parse(answer)));

    private static JsonObject Ask(string ollama, OpenAiQuirks? quirks = null) =>
        OpenAiFormat.ToRequest(JsonNode.Parse(ollama)!.AsObject(), quirks ?? None, hasThinkingSwitch: false);
}
