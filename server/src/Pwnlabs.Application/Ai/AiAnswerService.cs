using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Ai;

/// <param name="Status">Everything but 200 is an error for the room, so it never takes the reason for words of the model.</param>
public record AiReply(int Status, JsonObject Body)
{
    public static AiReply Refuse(int status, string why) => new(status, new JsonObject { ["error"] = why });
}

public interface IAiAnswerService
{
    /// <summary>Answers a lab as Ollama would.</summary>
    /// <param name="ticket">From the address the lab asked.</param>
    Task<AiReply> AnswerAsync(string ticket, JsonNode? question, CancellationToken ct);
}

/// <summary>
/// Stands between the labs and a model that is not on this server. The lab may be in the hands of a student, so what it
/// sends is only a wish: the ticket says which model answers, and the limits are set here.
/// </summary>
public class AiAnswerService(
    ISecretBox box,
    IAiRepository repository,
    IServerAi server,
    IAiProvider provider,
    ISessionNotifier notifier,
    ILogger<AiAnswerService> logger) : IAiAnswerService
{
    private const int MostWords = 1024;
    private const int MostContext = 16_384;

    // Two questions of a student at the same moment must not both get the last answer. pwnlabs is one process.
    private static readonly SemaphoreSlim Counting = new(1, 1);

    public async Task<AiReply> AnswerAsync(string ticket, JsonNode? question, CancellationToken ct)
    {
        if (AiTicket.Open(box, ticket) is not { } allowed) return AiReply.Refuse(404, "Nobody answers here.");
        if (Clean(question, allowed.Model) is not { } clean) return AiReply.Refuse(400, "This is not a question for a model.");

        try
        {
            return allowed.WithKey ? await AnswerWithKeyAsync(allowed, clean, ct) : await AnswerFromServerAsync(clean, ct);
        }
        catch (AiUnavailableException ex)
        {
            logger.LogWarning("A room got no answer from {Model}: {Reason}", allowed.Model, ex.Message);
            return AiReply.Refuse(503, "The model does not answer.");
        }
    }

    private async Task<AiReply> AnswerFromServerAsync(JsonObject question, CancellationToken ct) =>
        await server.GetAsync() is { } models
            ? Answer(question, await provider.ChatAsync(models.Source, question, ct))
            : throw new AiUnavailableException("this server has no AI any more");

    private async Task<AiReply> AnswerWithKeyAsync(AiTicket ticket, JsonObject question, CancellationToken ct)
    {
        if (await repository.GetKeyAsync(ticket.TeacherId) is not { } key) throw new AiUnavailableException("the teacher removed the key");
        if (box.Open(key.LockedKey, AiSecrets.Key) is not { } secret) throw new AiUnavailableException("the key was saved by another installation, so the teacher has to put it in again");

        var limit = int.MaxValue;
        if (ticket.SessionId is { } sessionId)
        {
            if (await repository.GetSessionAsync(sessionId) is not { Status: SessionStatus.Open } session) return AiReply.Refuse(403, "The session is not open.");
            limit = session.AnswersEach ?? key.AnswersEach;
        }

        if (await TakeAsync(ticket, limit) is not { } player) return AiReply.Refuse(429, "This student has no AI answers left in this session.");
        try
        {
            return Answer(question, await provider.ChatAsync(new AiSource(AiFormat.OpenAi, key.Address, secret, OnInternet: true), question, ct));
        }
        catch (AiUnavailableException)
        {
            await CountAsync(ticket, player, -1, limit);
            throw;
        }
    }

    /// <summary>Counts one answer before it is asked for. Null when nobody has any left; in a duel the one with more left pays.</summary>
    private async Task<Guid?> TakeAsync(AiTicket ticket, int limit)
    {
        await Counting.WaitAsync();
        try
        {
            var player = ticket.Players[0];
            if (ticket.SessionId is { } sessionId)
            {
                var used = new List<(Guid Player, int Answers)>();
                foreach (var each in ticket.Players) used.Add((each, await repository.CountAsync(sessionId, each)));
                (player, var least) = used.MinBy(u => u.Answers);
                if (least >= limit) return null;
            }

            await CountAsync(ticket, player, 1, limit);
            return player;
        }
        finally
        {
            Counting.Release();
        }
    }

    private async Task CountAsync(AiTicket ticket, Guid player, int answers, int limit)
    {
        await repository.AddUseAsync(ticket.TeacherId, player, ticket.SessionId, answers);
        if (ticket.SessionId is { } sessionId) await notifier.AnswersAsync(player, sessionId, new AiAnswers(await repository.CountAsync(sessionId, player), limit));
    }

    private static AiReply Answer(JsonObject question, JsonObject message) =>
        new(200, new JsonObject { ["model"] = question["model"]!.DeepClone(), ["message"] = message.DeepClone(), ["done"] = true });

    // Only the parts the rooms use, so nothing else reaches the model or the bill.
    private static JsonObject? Clean(JsonNode? question, string model)
    {
        if (question is not JsonObject asked || asked["messages"] is not JsonArray { Count: > 0 } messages || messages.Any(m => m is not JsonObject)) return null;

        var options = asked["options"] as JsonObject;
        var clean = new JsonObject
        {
            ["model"] = model,
            ["messages"] = messages.DeepClone(),
            ["stream"] = false,
            ["think"] = false,
            ["keep_alive"] = "15m",
            ["options"] = new JsonObject
            {
                ["temperature"] = Math.Clamp(NumberOf(options?["temperature"], 0), 0, 1),
                ["num_ctx"] = (int)Math.Clamp(NumberOf(options?["num_ctx"], 6144), 1024, MostContext),
                ["num_predict"] = (int)Math.Clamp(NumberOf(options?["num_predict"], 300), 1, MostWords)
            }
        };
        if (asked["tools"] is JsonArray { Count: > 0 } tools) clean["tools"] = tools.DeepClone();
        return clean;
    }

    private static double NumberOf(JsonNode? value, double usual) => value is JsonValue v && v.TryGetValue<double>(out var number) && !double.IsNaN(number) ? number : usual;
}
