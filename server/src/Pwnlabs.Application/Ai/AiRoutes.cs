using System.Text.Json;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Labs;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Ai;

/// <param name="WithKey">It answers through the API key of the teacher, not on the server.</param>
public record ChosenModel(string Name, bool WithKey = false);

/// <param name="IsElsewhere">Another computer runs the models, not this one.</param>
public record ServerModels(AiSource Source, bool IsElsewhere);

/// <summary>Who runs the models all teachers share.</summary>
public interface IServerAi
{
    /// <summary>Null when this installation has no AI.</summary>
    Task<ServerModels?> GetAsync();
}

/// <summary>Where the labs ask pwnlabs, when it stands between them and a model.</summary>
public interface IAiDoor
{
    /// <summary>The address a container uses, without a slash at the end. Opens the door when it is not open yet.</summary>
    Task<string> OpenAsync();
}

/// <summary>What a lab is allowed to ask. The lab carries it in the address of its model, locked, so it can neither read nor change it.</summary>
/// <param name="TeacherId">Whose key answers.</param>
/// <param name="Players">Who the answers count for: one, or the two of a duel.</param>
/// <param name="SessionId">Null when a teacher tries a room, or pwnlabs tests it.</param>
public record AiTicket(Guid TeacherId, Guid[] Players, Guid? SessionId, string Model, bool WithKey)
{
    public string Lock(ISecretBox box) => box.Lock(JsonSerializer.Serialize(this), AiSecrets.Ticket);

    public static AiTicket? Open(ISecretBox box, string locked) =>
        box.Open(locked, AiSecrets.Ticket) is { } text ? JsonSerializer.Deserialize<AiTicket>(text) : null;
}

/// <summary>What the secret box is used for here.</summary>
public static class AiSecrets
{
    public const string Key = "ai key";
    public const string Ticket = "ai ticket";
}

public interface IAiRoutes
{
    /// <summary>The model of a room for somebody who chose none.</summary>
    ChosenModel UsualOf(Room room);

    /// <summary>False when the server has no AI at all, or the room names no model.</summary>
    Task<bool> HasModelAsync(Room room);

    /// <summary>How a lab reaches a model. Throws ConflictException when it cannot.</summary>
    Task<LabAi> GetAsync(ChosenModel model, Guid teacherId, Guid[] players, Guid? sessionId);
}

/// <summary>
/// A lab reaches the Ollama of this server directly. For a key or another computer it goes through pwnlabs: the lab
/// never sees the key, and the answers are counted.
/// </summary>
public class AiRoutes(IServerAi server, IAiDoor door, ISecretBox box, IOptions<LabOptions> options) : IAiRoutes
{
    public ChosenModel UsualOf(Room room) => new(options.Value.AiModelOf(room));

    public async Task<bool> HasModelAsync(Room room) => UsualOf(room).Name != "" && await server.GetAsync() is not null;

    public async Task<LabAi> GetAsync(ChosenModel model, Guid teacherId, Guid[] players, Guid? sessionId)
    {
        if (!model.WithKey)
        {
            var models = await server.GetAsync();
            if (models is null || model.Name == "") throw new ConflictException("This room needs an AI model, and this server has none configured.");
            if (!models.IsElsewhere) return new LabAi(options.Value.AiBaseUrl, model.Name);
        }

        var ticket = new AiTicket(teacherId, players, sessionId, model.Name, model.WithKey);
        return new LabAi($"{await door.OpenAsync()}/{ticket.Lock(box)}", model.Name);
    }
}
