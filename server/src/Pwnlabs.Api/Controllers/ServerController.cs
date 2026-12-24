using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Pwnlabs.Api.Startup;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Application.Server;

namespace Pwnlabs.Api.Controllers;

/// <param name="MemoryMb">The memory the labs and the desktops may use.</param>
/// <param name="LabLimit">Labs at the same time.</param>
/// <param name="DesktopLimit">Kali desktops at the same time.</param>
public record ServerResponse(long MemoryMb, int LabLimit, int DesktopLimit, int DesktopMemoryMb, int DesktopMaxMemoryMb);

[Route("api/v1/server")]
[Authorize(Policies.Teacher)]
public class ServerController(IServerCapacity capacity, IOptions<DesktopOptions> desktops) : ApiController
{
    /// <summary>What a teacher needs to estimate if a session fits on this server.</summary>
    [HttpGet]
    public async Task<ServerResponse> Get()
    {
        var limits = await capacity.GetLimitsAsync();
        return new ServerResponse(limits.MemoryMb, limits.LabLimit, limits.DesktopLimit, desktops.Value.UsualMemoryMb, desktops.Value.MemoryMb);
    }
}
