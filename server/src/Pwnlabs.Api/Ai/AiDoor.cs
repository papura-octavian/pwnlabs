using System.Net;
using System.Net.NetworkInformation;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Labs;

namespace Pwnlabs.Api.Ai;

/// <summary>
/// A port of its own for the labs, apart from the one of the pages: it answers only POST /{ticket}/api/chat, over plain
/// HTTP, and only the containers of this computer reach it.
/// </summary>
public sealed class AiDoor(IServiceScopeFactory scopes, ILabOrchestrator orchestrator, IOptions<LabOptions> options, ILogger<AiDoor> logger) : IHostedService, IAiDoor, IDisposable
{
    private const long MostBytes = 256 * 1024;

    private readonly SemaphoreSlim _opening = new(1, 1);
    private WebApplication? _app;
    private string _address = "";

    // Open from the start, for the labs that were running before pwnlabs was started again.
    public async Task StartAsync(CancellationToken ct)
    {
        try
        {
            await OpenAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning("The AI rooms cannot ask pwnlabs yet: {Reason}", ex.Message);
        }
    }

    public async Task<string> OpenAsync()
    {
        await _opening.WaitAsync();
        try
        {
            if (_app is not null) return _address;

            var address = await FindAddressAsync();
            try
            {
                _app = await ListenAsync(address, options.Value.AiDoorPort);
            }
            catch (IOException ex) when (options.Value.AiDoorPort != 0)
            {
                logger.LogWarning("Port {Port} is taken, so the AI rooms get another one: {Reason}", options.Value.AiDoorPort, ex.Message);
                _app = await ListenAsync(address, 0);
            }

            _address = $"http://host.docker.internal:{new Uri(_app.Urls.First()).Port}";
            return _address;
        }
        finally
        {
            _opening.Release();
        }
    }

    public async Task StopAsync(CancellationToken ct)
    {
        if (_app is not null) await _app.StopAsync(ct);
    }

    public void Dispose()
    {
        (_app as IDisposable)?.Dispose();
        _opening.Dispose();
    }

    private async Task<WebApplication> ListenAsync(IPAddress address, int port)
    {
        // Empty: it must not take over the addresses and the certificate that pwnlabs itself is configured with.
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.WebHost.UseKestrelCore().ConfigureKestrel(server =>
        {
            server.Listen(address, port);
            server.Limits.MaxRequestBodySize = MostBytes;
        });
        builder.Services.AddRoutingCore();

        var app = builder.Build();
        app.UseRouting();
        app.MapPost("/{ticket}/api/chat", (RequestDelegate)AnswerAsync);
        try
        {
            await app.StartAsync();
            return app;
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }

    private async Task AnswerAsync(HttpContext context)
    {
        AiReply reply;
        try
        {
            var question = await JsonNode.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted);
            await using var scope = scopes.CreateAsyncScope();
            reply = await scope.ServiceProvider.GetRequiredService<IAiAnswerService>()
                .AnswerAsync((string)context.Request.RouteValues["ticket"]!, question, context.RequestAborted);
        }
        catch (Exception ex) when (ex is JsonException or BadHttpRequestException)
        {
            reply = AiReply.Refuse(StatusCodes.Status400BadRequest, "This is not a question for a model.");
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "A room could not be answered");
            reply = AiReply.Refuse(StatusCodes.Status500InternalServerError, "The model does not answer.");
        }

        context.Response.StatusCode = reply.Status;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(reply.Body.ToJsonString(), context.RequestAborted);
    }

    // Docker Desktop brings the containers to 127.0.0.1. On Linux they come to the address this computer has in the
    // network of Docker, which nobody outside can reach.
    private async Task<IPAddress> FindAddressAsync()
    {
        if (options.Value.AiDoorAddress is { Length: > 0 } chosen) return IPAddress.Parse(chosen);

        var bridge = await orchestrator.GetBridgeAddressAsync();
        return bridge is not null && NetworkInterface.GetAllNetworkInterfaces()
            .Any(card => card.GetIPProperties().UnicastAddresses.Any(a => a.Address.Equals(bridge))) ? bridge : IPAddress.Loopback;
    }
}
