using System.Text.Json.Nodes;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Server;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Ai;

/// <summary>Encrypts what the database keeps but nobody may read in it.</summary>
public interface ISecretBox
{
    /// <param name="purpose">Something locked for one purpose does not open for another.</param>
    string Lock(string text, string purpose);

    /// <summary>Null when it was not locked by this server, or somebody changed it.</summary>
    string? Open(string locked, string purpose);
}

/// <param name="OnInternet">Only an address of the internet is asked, never one of the network this server is in. For everything a teacher typed.</param>
public record AiSource(AiFormat Format, string Address, string? Key, bool OnInternet);

/// <summary>The programs and companies that answer for an AI model.</summary>
public interface IAiProvider
{
    /// <summary>The models behind an address. Throws ConflictException with a reason the teacher can act on.</summary>
    Task<List<InstalledModel>> GetModelsAsync(AiSource source, CancellationToken ct);

    /// <summary>One turn of a conversation. Throws AiUnavailableException when there is no answer.</summary>
    /// <param name="request">The body of Ollama's /api/chat, already checked.</param>
    /// <returns>The message of the model, as Ollama writes it.</returns>
    Task<JsonObject> ChatAsync(AiSource source, JsonObject request, CancellationToken ct);
}

/// <summary>Something answers, but not to this key.</summary>
public class AiKeyRefusedException(string message) : ConflictException(message);

/// <summary>The model did not answer. The message is for the log of the server, not for a student.</summary>
public class AiUnavailableException(string message) : Exception(message);

/// <param name="AnswersEach">Null when the session follows the number of its teacher.</param>
public record AiSession(SessionStatus Status, int? AnswersEach);

/// <summary>What one student got and may get in a session.</summary>
public record AiAnswers(int Used, int Limit);

public interface IAiRepository
{
    Task<TeacherAiKey?> GetKeyAsync(Guid teacherId);
    Task SaveKeyAsync(TeacherAiKey key);
    Task DeleteKeyAsync(Guid teacherId);

    Task<AiSession?> GetSessionAsync(Guid sessionId);

    /// <summary>The answers of one student in a session.</summary>
    Task<int> CountAsync(Guid sessionId, Guid studentId);

    /// <summary>All the answers through the key of a teacher since a day.</summary>
    Task<int> CountSinceAsync(Guid teacherId, DateOnly since);

    /// <summary>Saved at once.</summary>
    /// <param name="answers">Below zero to give some back.</param>
    Task AddUseAsync(Guid teacherId, Guid userId, Guid? sessionId, int answers);
}
