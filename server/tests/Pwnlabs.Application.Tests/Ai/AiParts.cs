using Microsoft.Extensions.Options;
using NSubstitute;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Labs;
using Pwnlabs.Domain.Enums;
using Pwnlabs.Infrastructure.Security;

namespace Pwnlabs.Application.Tests.Ai;

/// <summary>The parts that tests of rooms, labs and sessions need of the AI.</summary>
public static class AiParts
{
    public const string Door = "http://host.docker.internal:11435";

    public static readonly SecretBox Box = new(Options.Create(new JwtOptions { Key = "only for these tests, and long enough" }));

    /// <summary>The Ollama of the options, or the one of another computer.</summary>
    public static IServerAi Server(LabOptions options, string? elsewhere = null)
    {
        var server = Substitute.For<IServerAi>();
        server.GetAsync().Returns(_ => elsewhere is not null ? new ServerModels(new AiSource(AiFormat.Ollama, elsewhere, null, false), true)
            : options.HasAi ? new ServerModels(new AiSource(AiFormat.Ollama, options.AiBaseUrl, null, false), false) : null);
        return server;
    }

    public static AiRoutes Routes(LabOptions options, string? elsewhere = null)
    {
        var door = Substitute.For<IAiDoor>();
        door.OpenAsync().Returns(Door);
        return new AiRoutes(Server(options, elsewhere), door, Box, Options.Create(options));
    }

    public static AiTicket TicketOf(string baseUrl) => AiTicket.Open(Box, baseUrl[(Door.Length + 1)..])!;
}
