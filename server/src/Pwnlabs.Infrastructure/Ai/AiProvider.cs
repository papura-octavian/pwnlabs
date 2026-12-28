using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Server;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Infrastructure.Ai;

public sealed class AiProvider(ILogger<AiProvider> logger) : IAiProvider, IDisposable
{
    private const string Anthropic = "api.anthropic.com";
    private const string OpenRouter = "openrouter.ai";
    private const int Tries = 5;

    private static readonly TimeSpan ListPatience = TimeSpan.FromSeconds(15);
    // A room waits 180 seconds, and hears from pwnlabs before it gives up.
    private static readonly TimeSpan ChatPatience = TimeSpan.FromSeconds(170);
    private static readonly TimeSpan LongestPause = TimeSpan.FromSeconds(15);

    // Models that make something else than text.
    private static readonly string[] NotForChat = ["embed", "tts", "whisper", "transcribe", "dall-e", "image", "audio", "realtime", "moderation", "sora", "veo"];

    private readonly HttpClient _internet = Create(onInternet: true);
    private readonly HttpClient _network = Create(onInternet: false);
    private readonly ConcurrentDictionary<(string Address, string Model), OpenAiQuirks> _quirks = new();

    public async Task<List<InstalledModel>> GetModelsAsync(AiSource source, CancellationToken ct)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(ListPatience);
        try
        {
            // The list of OpenRouter is open to everybody, so it says nothing about the key.
            if (Uri(source.Address).Host == OpenRouter) await GetAsync(source, "/key", limit.Token);

            var isOllama = source.Format == AiFormat.Ollama;
            var body = await GetAsync(source, isOllama ? "/api/tags" : Uri(source.Address).Host == Anthropic ? "/models?limit=1000" : "/models", limit.Token);
            var models = (body as JsonObject)?[isOllama ? "models" : "data"] as JsonArray ?? throw new JsonException("no list of models");
            return (isOllama ? models.OfType<JsonObject>().Select(ToOllamaModel) : models.OfType<JsonObject>().Select(ToModel)).OfType<InstalledModel>().ToList();
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            throw new ConflictException("Something answers at this address, but it is not an API that is compatible with OpenAI. Check the address in the documentation.");
        }
        catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            var isRefused = ex is HttpRequestException { StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.BadRequest };
            throw isRefused ? new AiKeyRefusedException("The key is not accepted at this address. Copy it again, or make a new one there.") : new ConflictException(ReasonOf(ex));
        }
    }

    public async Task<JsonObject> ChatAsync(AiSource source, JsonObject request, CancellationToken ct)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(ChatPatience);
        try
        {
            return source.Format == AiFormat.Ollama ? await AskOllamaAsync(source, request, limit.Token) : await AskOpenAiAsync(source, request, limit.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            throw new AiUnavailableException($"{Uri(source.Address).Host} did not answer: {ex.Message}");
        }
    }

    private async Task<JsonObject> AskOllamaAsync(AiSource source, JsonObject request, CancellationToken ct)
    {
        using var response = await SendAsync(source, HttpMethod.Post, "/api/chat", request, ct);
        if (!response.IsSuccessStatusCode) throw await RefusalAsync(source, response, ct);
        return (await ReadAsync(response, ct))?["message"] as JsonObject ?? throw new JsonException("an answer without a message");
    }

    private async Task<JsonObject> AskOpenAiAsync(AiSource source, JsonObject request, CancellationToken ct)
    {
        var model = (source.Address, request["model"]!.GetValue<string>());
        var quirks = _quirks.GetValueOrDefault(model) ?? new OpenAiQuirks();
        for (var attempt = 1; ; attempt++)
        {
            var question = OpenAiFormat.ToRequest(request, quirks, hasThinkingSwitch: Uri(source.Address).Host == Anthropic);
            using var response = await SendAsync(source, HttpMethod.Post, "/chat/completions", question, ct);
            if (response.IsSuccessStatusCode)
            {
                var answer = await ReadAsync(response, ct);
                if (!quirks.ThinksLong && attempt < Tries && OpenAiFormat.WasCutOff(answer))
                {
                    quirks = quirks with { ThinksLong = true };
                    continue;
                }

                _quirks[model] = quirks;
                return OpenAiFormat.ToOllamaMessage(answer) ?? throw new JsonException("an answer without a message");
            }

            // A whole class asks at the same time, and a new account may not ask that often yet.
            if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
            {
                var asked = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(2 * attempt);
                if (attempt < Tries && asked <= LongestPause)
                {
                    await Task.Delay(asked, ct);
                    continue;
                }
            }

            if (attempt < Tries && response.StatusCode == HttpStatusCode.BadRequest && quirks.After(await response.Content.ReadAsStringAsync(ct)) is { } learned)
            {
                quirks = learned;
                continue;
            }

            throw await RefusalAsync(source, response, ct);
        }
    }

    private async Task<AiUnavailableException> RefusalAsync(AiSource source, HttpResponseMessage response, CancellationToken ct)
    {
        var text = await response.Content.ReadAsStringAsync(ct);
        if (source.Key is { Length: > 0 } key) text = text.Replace(key, "***");
        return new AiUnavailableException($"{Uri(source.Address).Host} answered {(int)response.StatusCode}: {(text.Length > 300 ? text[..300] : text)}");
    }

    private async Task<JsonNode?> GetAsync(AiSource source, string path, CancellationToken ct)
    {
        using var response = await SendAsync(source, HttpMethod.Get, path, null, ct);
        response.EnsureSuccessStatusCode();
        return await ReadAsync(response, ct);
    }

    private static async Task<JsonNode?> ReadAsync(HttpResponseMessage response, CancellationToken ct) =>
        JsonNode.Parse(await response.Content.ReadAsStringAsync(ct));

    private Task<HttpResponseMessage> SendAsync(AiSource source, HttpMethod method, string path, JsonObject? body, CancellationToken ct)
    {
        var request = new HttpRequestMessage(method, source.Address + path);
        // As one text with its length: a small server may not read a body that comes in chunks.
        if (body is not null) request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        if (source.Key is { Length: > 0 } key)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            if (request.RequestUri!.Host == Anthropic)
            {
                // Its list of models is not a part of what it copied from OpenAI.
                request.Headers.Add("x-api-key", key);
                request.Headers.Add("anthropic-version", "2023-06-01");
            }
        }

        return (source.OnInternet ? _internet : _network).SendAsync(request, ct);
    }

    private string ReasonOf(Exception ex)
    {
        logger.LogInformation("The models of an address could not be read: {Reason}", ex.Message);
        for (var inner = ex; inner is not null; inner = inner.InnerException!)
        {
            if (inner is ClosedAddressException) return "This address is not on the internet. The owner of the server can use a computer of this network, on the Server page.";
        }

        return (ex as HttpRequestException)?.StatusCode switch
        {
            HttpStatusCode.PaymentRequired or HttpStatusCode.TooManyRequests => "The company does not answer this key now. Look in your account there if it has money left.",
            HttpStatusCode.NotFound => "There is no list of models at this address. Check it in the documentation of the company; it often ends in /v1.",
            _ => "Nothing answers at this address. Check it in the documentation of the company."
        };
    }

    private static InstalledModel? ToOllamaModel(JsonObject model) => model["name"]?.GetValue<string>() is not { } name ? null
        : new InstalledModel(name, (model["size"]?.GetValue<long>() ?? 0) / (1024 * 1024),
            model["capabilities"] is not JsonArray can || can.Any(c => c?.GetValue<string>() == "completion"));

    // Google puts the kind in front of the name.
    private static InstalledModel? ToModel(JsonObject model) => model["id"]?.GetValue<string>() is not { } id ? null
        : new InstalledModel(id.StartsWith("models/") ? id["models/".Length..] : id, 0, !NotForChat.Any(kind => id.Contains(kind, StringComparison.OrdinalIgnoreCase)));

    private static Uri Uri(string address) => new(address);

    // An answer could send the question on to another address, so it is not followed there.
    private static HttpClient Create(bool onInternet)
    {
        var handler = new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false, UseCookies = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5) };
        if (onInternet) handler.ConnectCallback = ConnectOnInternetAsync;
        return new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan, MaxResponseContentBufferSize = 8 * 1024 * 1024 };
    }

    // The check is on the address the connection goes to. A name could answer with another one when it is looked up again.
    private static async ValueTask<Stream> ConnectOnInternetAsync(SocketsHttpConnectionContext context, CancellationToken ct)
    {
        var found = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct);
        var open = found.Where(InternetAddress.Is).OrderBy(a => a.AddressFamily == AddressFamily.InterNetwork ? 0 : 1).ToArray();
        if (open.Length == 0) throw new ClosedAddressException();

        Exception? last = null;
        foreach (var address in open)
        {
            var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(address, context.DnsEndPoint.Port, ct);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (SocketException ex)
            {
                socket.Dispose();
                last = ex;
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        throw last!;
    }

    private sealed class ClosedAddressException() : Exception("Not an address of the internet.");

    public void Dispose()
    {
        _internet.Dispose();
        _network.Dispose();
    }
}
