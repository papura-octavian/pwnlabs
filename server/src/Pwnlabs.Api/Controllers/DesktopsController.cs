using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pwnlabs.Api.Startup;
using Pwnlabs.Application.Desktops;

namespace Pwnlabs.Api.Controllers;

/// <summary>The student's Kali in one session.</summary>
[Route("api/v1/my-sessions/{sessionId:guid}/desktop")]
[Authorize(Policies.Student)]
public class DesktopsController(IDesktopService desktops) : ApiController
{
    [HttpGet]
    public Task<DesktopResponse> Get(Guid sessionId) => desktops.GetAsync(CurrentUserId, sessionId);

    [HttpPost]
    public async Task<DesktopResponse> Start(Guid sessionId)
    {
        await desktops.StartAsync(CurrentUserId, sessionId);
        return await desktops.GetAsync(CurrentUserId, sessionId);
    }

    [HttpDelete]
    public async Task<IActionResult> Stop()
    {
        await desktops.StopAsync(CurrentUserId);
        return NoContent();
    }
}

/// <summary>The Kali of a teacher who tries a room, outside any session.</summary>
[Route("api/v1/desktop")]
[Authorize(Policies.Teacher)]
public class OwnDesktopController(IDesktopService desktops) : ApiController
{
    [HttpGet]
    public async Task<OwnDesktopResponse> Get() =>
        new((await desktops.GetAsync(CurrentUserId, null)).IsRunning, await desktops.IsOfferedAsync());

    [HttpPost]
    public async Task<OwnDesktopResponse> Start()
    {
        await desktops.StartAsync(CurrentUserId, null);
        return await Get();
    }

    [HttpDelete]
    public async Task<IActionResult> Stop()
    {
        await desktops.StopAsync(CurrentUserId);
        return NoContent();
    }
}

/// <summary>
/// The screens, as WebSockets that carry the VNC protocol. The token comes in the address, because
/// a browser cannot set headers on a WebSocket. Over HTTP/2, which browsers use when they talk to this program
/// without a proxy in front, a WebSocket opens with CONNECT and not with GET.
/// </summary>
[Route(Path)]
public class ScreensController(IDesktopService desktops, DesktopScreens screens, IHostApplicationLifetime lifetime) : ApiController
{
    public const string Path = "/api/v1/screens";

    [AcceptVerbs("GET", "CONNECT", Route = "mine")]
    [Authorize]
    public async Task<IActionResult> Mine()
    {
        if (!HttpContext.WebSockets.IsWebSocketRequest) return BadRequest();
        var screen = await desktops.GetScreenAsync(CurrentUserId);
        using (screens.Open(screen.DesktopId)) await ConnectAsync(screen.Port);
        return new EmptyResult();
    }

    [AcceptVerbs("GET", "CONNECT", Route = "{sessionId:guid}/{studentId:guid}")]
    [Authorize(Policies.Teacher)]
    public async Task<IActionResult> Watch(Guid sessionId, Guid studentId)
    {
        if (!HttpContext.WebSockets.IsWebSocketRequest) return BadRequest();
        var screen = await desktops.WatchAsync(CurrentUserId, sessionId, studentId);
        await ConnectAsync(screen.Port);
        return new EmptyResult();
    }

    private async Task ConnectAsync(int port)
    {
        using var vnc = new TcpClient { NoDelay = true };
        await vnc.ConnectAsync(IPAddress.Loopback, port);
        using var socket = await HttpContext.WebSockets.AcceptWebSocketAsync();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(HttpContext.RequestAborted, lifetime.ApplicationStopping);

        var stream = vnc.GetStream();
        await Task.WhenAny(ToBrowserAsync(stream, socket, stop.Token), FromBrowserAsync(socket, stream, stop.Token));
        await stop.CancelAsync();
    }

    private static async Task ToBrowserAsync(NetworkStream from, WebSocket to, CancellationToken ct)
    {
        try
        {
            var buffer = new byte[64 * 1024];
            int read;
            while ((read = await from.ReadAsync(buffer, ct)) > 0)
            {
                await to.SendAsync(buffer.AsMemory(0, read), WebSocketMessageType.Binary, true, ct);
            }

            await to.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "The desktop stopped.", ct);
        }
        catch (Exception ex) when (ex is IOException or WebSocketException or OperationCanceledException)
        {
            // Either side left.
        }
    }

    private static async Task FromBrowserAsync(WebSocket from, NetworkStream to, CancellationToken ct)
    {
        try
        {
            var buffer = new byte[16 * 1024];
            while (true)
            {
                var message = await from.ReceiveAsync(buffer.AsMemory(), ct);
                if (message.MessageType == WebSocketMessageType.Close) return;
                await to.WriteAsync(buffer.AsMemory(0, message.Count), ct);
            }
        }
        catch (Exception ex) when (ex is IOException or WebSocketException or OperationCanceledException)
        {
            // Either side left.
        }
    }
}
