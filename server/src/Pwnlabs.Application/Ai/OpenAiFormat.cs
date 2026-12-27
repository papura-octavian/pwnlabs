using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pwnlabs.Application.Ai;

/// <summary>What one model does not accept. Companies differ here, and so do the models of one company.</summary>
/// <param name="ThinksLong">It thought until its limit and had no words left for the answer.</param>
public record OpenAiQuirks(bool NoTemperature = false, bool NewLimitName = false, bool NoThinkingSwitch = false, bool ThinksLong = false)
{
    /// <summary>Learns from the text of a refusal. Null when it says nothing new, so asking again would not help.</summary>
    public OpenAiQuirks? After(string refusal)
    {
        bool Names(string field) => refusal.Contains(field, StringComparison.OrdinalIgnoreCase);
        if (!NoThinkingSwitch && Names("thinking")) return this with { NoThinkingSwitch = true };
        if (!NoTemperature && Names("temperature")) return this with { NoTemperature = true };
        if (!NewLimitName && Names("max_tokens")) return this with { NewLimitName = true };
        return null;
    }
}

/// <summary>
/// The rooms speak the language of Ollama. Almost every company understands the one of OpenAI, so this translates a
/// question there and the answer back.
/// </summary>
public static class OpenAiFormat
{
    // Many models think before they answer, and their thoughts count as a part of the answer.
    private const int RoomToThink = 1024;
    private const int MoreRoomToThink = 8192;

    /// <param name="hasThinkingSwitch">The API lets the question turn the thinking off, which is faster and cheaper.</param>
    public static JsonObject ToRequest(JsonObject ollama, OpenAiQuirks quirks, bool hasThinkingSwitch)
    {
        var options = ollama["options"] as JsonObject;
        var request = new JsonObject
        {
            ["model"] = ollama["model"]?.DeepClone(),
            ["messages"] = ToMessages(ollama["messages"] as JsonArray ?? []),
            [quirks.NewLimitName ? "max_completion_tokens" : "max_tokens"] = (options?["num_predict"]?.GetValue<int>() ?? 300) + (quirks.ThinksLong ? MoreRoomToThink : RoomToThink)
        };

        if (!quirks.NoTemperature && options?["temperature"] is { } temperature) request["temperature"] = temperature.DeepClone();
        if (hasThinkingSwitch && !quirks.NoThinkingSwitch) request["thinking"] = new JsonObject { ["type"] = "disabled" };
        if (ollama["tools"] is JsonArray { Count: > 0 } tools) request["tools"] = tools.DeepClone();
        return request;
    }

    /// <summary>The model only thought, and was cut off before it said something.</summary>
    public static bool WasCutOff(JsonNode? answer) => answer?["choices"]?[0]?["finish_reason"]?.ToString() == "length"
        && ToOllamaMessage(answer) is { } message && message["tool_calls"] is null && string.IsNullOrWhiteSpace(message["content"]!.ToString());

    /// <summary>The message of the answer as Ollama writes it. Null when there is none.</summary>
    public static JsonObject? ToOllamaMessage(JsonNode? answer)
    {
        if (answer is not JsonObject body || body["choices"] is not JsonArray { Count: > 0 } choices || choices[0]?["message"] is not JsonObject said) return null;

        var message = new JsonObject { ["role"] = "assistant", ["content"] = TextOf(said["content"]) };
        if (said["tool_calls"] is not JsonArray { Count: > 0 } calls) return message;

        message["tool_calls"] = new JsonArray(calls.OfType<JsonObject>().Select(call => (JsonNode)new JsonObject
        {
            ["function"] = new JsonObject
            {
                ["name"] = call["function"]?["name"]?.DeepClone(),
                ["arguments"] = ArgumentsOf(call["function"]?["arguments"])
            }
        }).ToArray());
        return message;
    }

    // Ollama matches the result of a tool by its place, OpenAI by an id.
    private static JsonArray ToMessages(JsonArray messages)
    {
        var result = new JsonArray();
        var waiting = new Queue<string>();
        var count = 0;

        foreach (var message in messages.OfType<JsonObject>())
        {
            var role = message["role"]?.GetValue<string>();
            var next = new JsonObject { ["role"] = role, ["content"] = message["content"]?.DeepClone() ?? "" };

            if (role == "tool")
            {
                next["tool_call_id"] = waiting.TryDequeue(out var id) ? id : "call_0";
            }
            else if (message["tool_calls"] is JsonArray { Count: > 0 } calls)
            {
                waiting.Clear();
                next["tool_calls"] = new JsonArray(calls.OfType<JsonObject>().Select(call =>
                {
                    var id = $"call_{++count}";
                    waiting.Enqueue(id);
                    var arguments = call["function"]?["arguments"];
                    return (JsonNode)new JsonObject
                    {
                        ["id"] = id,
                        ["type"] = "function",
                        ["function"] = new JsonObject
                        {
                            ["name"] = call["function"]?["name"]?.DeepClone(),
                            ["arguments"] = arguments is null ? "{}" : arguments.ToJsonString()
                        }
                    };
                }).ToArray());
            }

            result.Add((JsonNode)next);
        }

        return result;
    }

    // Usually a text, but the answer may also come in parts.
    private static string TextOf(JsonNode? content) => content switch
    {
        JsonArray parts => string.Concat(parts.OfType<JsonObject>().Select(p => p["text"]?.ToString())),
        null => "",
        _ => content.ToString()
    };

    // A model writes the arguments itself, so they can be broken.
    private static JsonNode ArgumentsOf(JsonNode? written)
    {
        if (written is JsonObject ready) return ready.DeepClone();
        try
        {
            return JsonNode.Parse(written?.ToString() ?? "{}") as JsonObject ?? new JsonObject();
        }
        catch (JsonException)
        {
            return new JsonObject();
        }
    }
}
