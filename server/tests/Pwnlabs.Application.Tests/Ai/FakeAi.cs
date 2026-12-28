using System.Net;
using System.Text;

namespace Pwnlabs.Application.Tests.Ai;

/// <summary>A server on this computer that answers like the API of a company.</summary>
public sealed class FakeAi : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly Queue<(int Status, string Body, string? Header)> _answers = new();

    public string Address { get; }
    public List<(string Path, string? Key, string Body)> Asked { get; } = [];

    /// <summary>What the last request said about its length; -1 when it said nothing.</summary>
    public long LastLength { get; private set; }

    public FakeAi()
    {
        // A port that was free a moment ago can be taken again, so it is tried more than once.
        for (var attempt = 0; ; attempt++)
        {
            Address = $"http://127.0.0.1:{Random.Shared.Next(20_000, 60_000)}";
            _listener.Prefixes.Clear();
            _listener.Prefixes.Add(Address + "/");
            try
            {
                _listener.Start();
                break;
            }
            catch (HttpListenerException) when (attempt < 20)
            {
                _listener = new HttpListener();
            }
        }

        _ = AnswerAsync();
    }

    public FakeAi Then(int status, string body, string? header = null)
    {
        _answers.Enqueue((status, body, header));
        return this;
    }

    private async Task AnswerAsync()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
            {
                return;
            }

            LastLength = context.Request.ContentLength64;
            using var reader = new StreamReader(context.Request.InputStream);
            Asked.Add((context.Request.RawUrl!, context.Request.Headers["Authorization"], await reader.ReadToEndAsync()));
            var (status, body, header) = _answers.TryDequeue(out var next) ? next : (404, "{}", null);
            context.Response.StatusCode = status;
            if (header is not null) context.Response.Headers.Add(header);
            await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(body));
            context.Response.Close();
        }
    }

    public void Dispose() => _listener.Close();
}
