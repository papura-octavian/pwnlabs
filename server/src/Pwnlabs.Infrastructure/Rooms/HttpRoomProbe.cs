using System.Diagnostics;
using Pwnlabs.Application.Rooms.Teacher;

namespace Pwnlabs.Infrastructure.Rooms;

public class HttpRoomProbe(IHttpClientFactory http) : IRoomProbe
{
    public async Task<bool> AnswersAsync(int port, TimeSpan timeout, CancellationToken ct)
    {
        using var client = http.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(5);
        var clock = Stopwatch.StartNew();

        while (clock.Elapsed < timeout)
        {
            try
            {
                // Any answer counts, also "401" or "404": it comes from the room.
                using var response = await client.GetAsync($"http://127.0.0.1:{port}/", HttpCompletionOption.ResponseHeadersRead, ct);
                return true;
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                await Task.Delay(500, ct);
            }
        }

        return false;
    }
}
