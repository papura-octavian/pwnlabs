using System.Text;
using Docker.DotNet;
using Docker.DotNet.Models;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Rooms.Teacher;

namespace Pwnlabs.Infrastructure.Rooms;

public sealed class DockerRoomBuilder(IOptions<TeacherRoomOptions> options) : IRoomBuilder, IDisposable
{
    private readonly DockerClient _docker = new DockerClientConfiguration { }.CreateClient();

    public async Task<string> BuildAsync(string contextPath, string image, CancellationToken ct)
    {
        var output = new StringBuilder();
        string? error = null;
        var progress = new Output(message =>
        {
            output.Append(message.Stream);
            error ??= message.Error?.Message;
        });

        var memory = options.Value.BuildMemoryMb * 1024L * 1024L;
        await using var context = File.OpenRead(contextPath);
        try
        {
            await _docker.Images.BuildImageFromDockerfileAsync(new ImageBuildParameters
            {
                Tags = [image],
                Memory = memory,
                MemorySwap = memory,
                Remove = true,
                ForceRemove = true
            }, context, [], new Dictionary<string, string>(), progress, ct);
        }
        catch (DockerApiException ex)
        {
            throw new RoomBuildException("The build failed: " + ex.Message, output.ToString());
        }

        return error is null ? output.ToString() : throw new RoomBuildException("The build failed: " + error, output.ToString());
    }

    public async Task RemoveImageAsync(string image)
    {
        try
        {
            await _docker.Images.DeleteImageAsync(image, new ImageDeleteParameters { Force = true });
        }
        catch (DockerApiException)
        {
            // Already gone, or a lab still uses it: then it stays until it is cleaned by hand.
        }
    }

    public void Dispose() => _docker.Dispose();

    // Progress<T> reports on other threads and later; the log needs every line, in order, before the method returns.
    private sealed class Output(Action<JSONMessage> report) : IProgress<JSONMessage>
    {
        public void Report(JSONMessage value)
        {
            lock (report) report(value);
        }
    }
}
