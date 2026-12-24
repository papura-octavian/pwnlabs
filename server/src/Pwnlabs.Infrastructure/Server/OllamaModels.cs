using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Server;

namespace Pwnlabs.Infrastructure.Server;

public class OllamaModels(IOptions<LabOptions> options, IHttpClientFactory http, ILogger<OllamaModels> logger) : IAiModels
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    private sealed record Tags(List<Tag>? Models);
    private sealed record Tag(string Name, long Size);

    public async Task<List<InstalledModel>?> GetAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(options.Value.AiBaseUrl)) return null;
        try
        {
            using var client = CreateClient();
            var tags = await client.GetFromJsonAsync<Tags>("api/tags", ct);
            return tags?.Models?.Select(m => new InstalledModel(m.Name, m.Size / (1024 * 1024))).ToList() ?? [];
        }
        catch (Exception ex) when (IsUnreachable(ex, ct))
        {
            logger.LogInformation("Ollama does not answer: {Reason}", ex.Message);
            return null;
        }
    }

    public async Task RemoveAsync(string name, CancellationToken ct)
    {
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
