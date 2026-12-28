using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Server;

namespace Pwnlabs.Infrastructure.Server;

public class OllamaModels(IOptions<LabOptions> options, IServerAi server, IAiProvider provider, IHttpClientFactory http, ILogger<OllamaModels> logger) : IAiModels
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    private sealed record Tags(List<Tag>? Models);
    private sealed record Tag(string Name, long Size, List<string>? Capabilities);
    private sealed record PullLine(string? Digest, long Total, long Completed, string? Status, string? Error);

    // Checking a large file after its download takes a while, and Ollama is silent meanwhile.
    private static readonly TimeSpan PullSilence = TimeSpan.FromMinutes(5);

    public async Task<List<InstalledModel>?> GetAsync(CancellationToken ct)
    {
        if (await server.GetAsync() is not { } models) return null;
        if (models.IsElsewhere) return await GetElsewhereAsync(models.Source, ct);
        try
        {
            using var client = CreateClient();
            var tags = await client.GetFromJsonAsync<Tags>("api/tags", ct);
            return tags?.Models?.Select(m => new InstalledModel(m.Name, ToMb(m.Size), m.Capabilities?.Contains("completion") ?? true)).ToList() ?? [];
        }
        catch (Exception ex) when (IsUnreachable(ex, ct))
        {
            logger.LogInformation("Ollama does not answer: {Reason}", ex.Message);
            return null;
        }
    }

    private async Task<List<InstalledModel>?> GetElsewhereAsync(AiSource source, CancellationToken ct)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(ct);
        patience.CancelAfter(Patience);
        try
        {
            return await provider.GetModelsAsync(source, patience.Token);
        }
        catch (Exception ex) when (ex is ConflictException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogInformation("The computer with the AI models does not answer: {Reason}", ex.Message);
            return null;
        }
    }

    public async Task<bool> AreElsewhereAsync() => await server.GetAsync() is { IsElsewhere: true };

    public async Task RemoveAsync(string name, CancellationToken ct)
    {
        if (await AreElsewhereAsync()) throw new ConflictException("The AI models are on another computer. Remove it there.");
        try
        {
            using var client = CreateClient();
            using var request = new HttpRequestMessage(HttpMethod.Delete, "api/delete") { Content = JsonContent.Create(new { model = name }) };
            using var response = await client.SendAsync(request, ct);

            // Somebody removed it in the meantime.
            if (response.StatusCode != HttpStatusCode.NotFound) response.EnsureSuccessStatusCode();
        }
        catch (Exception ex) when (IsUnreachable(ex, ct))
        {
            throw new ConflictException("Ollama did not remove the model.");
        }
    }

    public async Task PullAsync(string name, Func<long, long, Task> report, CancellationToken ct)
    {
        if (await AreElsewhereAsync()) throw new ConflictException($"The AI models are on another computer, and it does not have {name}. The owner can download it there.");
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(ct);
        patience.CancelAfter(PullSilence);
        try
        {
            using var client = CreateClient();
            client.Timeout = Timeout.InfiniteTimeSpan;
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/pull") { Content = JsonContent.Create(new { model = name }) };
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, patience.Token);
            using var lines = new StreamReader(await response.Content.ReadAsStreamAsync(patience.Token));

            // One line for each step; a model comes in several files.
            var files = new Dictionary<string, (long Done, long Total)>();
            var finished = false;
            while (await lines.ReadLineAsync(patience.Token) is { } text)
            {
                patience.CancelAfter(PullSilence);
                if (text == "") continue;
                var line = JsonSerializer.Deserialize<PullLine>(text, JsonSerializerOptions.Web)!;
                if (line.Error is not null) throw new ConflictException($"Ollama could not download {name}: {line.Error}");
                finished |= line.Status == "success";

                if (line.Digest is null || line.Total == 0) continue;
                files[line.Digest] = (line.Completed, line.Total);
                await report(ToMb(files.Values.Sum(f => f.Done)), Math.Max(1, ToMb(files.Values.Sum(f => f.Total))));
            }

            if (!finished) throw new ConflictException($"Ollama stopped before {name} was downloaded.");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning("The model {Model} was not downloaded: {Reason}", name, ex.Message);
            throw new ConflictException($"Ollama stopped answering while it downloaded {name}.");
        }
    }

    private static long ToMb(long bytes) => bytes / (1024 * 1024);

    // The setting is the address a container uses. For this process, the computer itself is 127.0.0.1.
    private HttpClient CreateClient()
    {
        var address = new UriBuilder(options.Value.AiBaseUrl.TrimEnd('/') + "/");
        if (address.Host == "host.docker.internal") address.Host = "127.0.0.1";

        var client = http.CreateClient();
        client.BaseAddress = address.Uri;
        client.Timeout = Patience;
        return client;
    }

    private static bool IsUnreachable(Exception ex, CancellationToken ct) =>
        ex is HttpRequestException or JsonException || ex is TaskCanceledException && !ct.IsCancellationRequested;
}
