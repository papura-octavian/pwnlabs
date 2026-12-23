using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Labs;

namespace Pwnlabs.Infrastructure.Labs;

/// <summary>
/// One listening port per lab. It passes raw TCP, so every tool and every protocol works and the
/// links inside a room stay valid, which would not hold behind a path such as /labs/{id}/.
/// </summary>
public sealed class TcpLabGateway : ILabGateway, IDisposable
{
    private readonly LabOptions _options;
    private readonly LabAccessList _access;
    private readonly ILogger<TcpLabGateway> _logger;
    private readonly ConcurrentDictionary<Guid, Door> _doors = new();
    private readonly Lock _opening = new();

    public TcpLabGateway(IOptions<LabOptions> options, LabAccessList access, ILogger<TcpLabGateway> logger)
    {
        _options = options.Value;
        _access = access;
        _logger = logger;
    }

    public int Open(Guid labId, Guid ownerId, int containerPort, int? publicPort = null)
    {
        Close(labId);

        TcpListener listener;
        lock (_opening)
        {
            listener = publicPort is null ? ListenOnFreePort() : Listen(publicPort.Value);
        }

        var door = new Door(listener, ownerId, containerPort, new CancellationTokenSource());
        _doors[labId] = door;
        _ = AcceptAsync(labId, door);

        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    public void Close(Guid labId)
    {
        if (_doors.TryRemove(labId, out var door))
        {
            door.Stop.Cancel();
            door.Listener.Stop();
        }
    }

    public void Dispose()
    {
        foreach (var labId in _doors.Keys) Close(labId);
    }

    private TcpListener Listen(int port)
    {
        var listener = new TcpListener(IPAddress.Parse(_options.BindAddress), port);
        listener.Start();
        return listener;
    }

    private TcpListener ListenOnFreePort()
    {
        if (string.IsNullOrWhiteSpace(_options.HostPortRange)) return Listen(0);

        var range = _options.HostPortRange.Split('-');
        for (var port = int.Parse(range[0]); port <= int.Parse(range[^1]); port++)
        {
            try
            {
                return Listen(port);
            }
            catch (SocketException)
            {
                // Taken by another lab or program: try the next one.
            }
        }

        throw new ConflictException("The server has no free port for a new lab. Please try again in a few minutes.");
    }

    private async Task AcceptAsync(Guid labId, Door door)
    {
        using var places = new SemaphoreSlim(_options.MaxConnectionsPerLab);
        var stop = door.Stop.Token;

        while (!stop.IsCancellationRequested)
        {
            try
            {
                await places.WaitAsync(stop);
                var client = await door.Listener.AcceptTcpClientAsync(stop);
                _ = ServeAsync(client, door, stop).ContinueWith(_ => places.Release(), TaskScheduler.Default);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex) when (!stop.IsCancellationRequested)
            {
                // A client that hung up before it was accepted must not close the lab for everyone.
                _logger.LogWarning(ex, "Lab {LabId} could not accept a connection", labId);
                places.Release();
            }
            catch
            {
                return;
            }
        }
    }

    private async Task ServeAsync(TcpClient client, Door door, CancellationToken stop)
    {
        using (client)
        {
            try
            {
                var address = ((IPEndPoint)client.Client.RemoteEndPoint!).Address;
                if (!_access.IsAllowed(door.OwnerId, address))
                {
                    await RefuseAsync(client, stop);
                    return;
                }

                using var lab = new TcpClient();
                await lab.ConnectAsync(IPAddress.Loopback, door.ContainerPort, stop);
                await Task.WhenAll(CopyAsync(client, lab, stop), CopyAsync(lab, client, stop));
            }
            catch
            {
                // Either side hung up, or the lab was stopped.
            }
        }
    }

    // Copies one direction, then tells the other side that nothing more will come.
    private static async Task CopyAsync(TcpClient from, TcpClient to, CancellationToken stop)
    {
        try
        {
            await from.GetStream().CopyToAsync(to.GetStream(), stop);
            to.Client.Shutdown(SocketShutdown.Send);
        }
        catch
        {
            // One broken direction ends the whole connection.
            from.Close();
            to.Close();
            throw;
        }
    }

    // Almost every visitor is a browser, so the refusal is an answer it can show.
    private static async Task RefuseAsync(TcpClient client, CancellationToken stop)
    {
        const string text = "This lab belongs to another user. To use your own lab from this device, sign in to pwnlabs on it first.\n";
        var answer = $"HTTP/1.1 403 Forbidden\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Length: {text.Length}\r\nConnection: close\r\n\r\n{text}";

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(TimeSpan.FromSeconds(5));

        // The request is read first; closing with unread data would drop the answer.
        var stream = client.GetStream();
        await stream.ReadAsync(new byte[8192], limit.Token);
        await stream.WriteAsync(Encoding.ASCII.GetBytes(answer), limit.Token);
        client.Client.Shutdown(SocketShutdown.Send);
    }

    private sealed record Door(TcpListener Listener, Guid OwnerId, int ContainerPort, CancellationTokenSource Stop);
}
