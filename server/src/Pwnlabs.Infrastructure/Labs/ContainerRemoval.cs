using System.Net;
using Docker.DotNet;
using Docker.DotNet.Models;

namespace Pwnlabs.Infrastructure.Labs;

internal static class ContainerRemoval
{
    /// <summary>Stops and removes a container. Returns when it is gone, whoever removed it.</summary>
    public static async Task RemoveAsync(DockerClient docker, string container)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await docker.Containers.RemoveContainerAsync(container, new ContainerRemoveParameters { Force = true });
                return;
            }
            catch (DockerContainerNotFoundException)
            {
                return;
            }
            catch (DockerApiException ex) when (ex.StatusCode == HttpStatusCode.Conflict && attempt < 20)
            {
                // Someone else is removing it right now. Its network can be deleted only after that.
                await Task.Delay(500);
            }
        }
    }
}
