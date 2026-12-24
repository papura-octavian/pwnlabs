using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Pwnlabs.Api.Startup;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Desktops;

namespace Pwnlabs.Api.Controllers;

/// <param name="MemoryMb">All the memory of the machine the labs run on.</param>
/// <param name="DesktopLimit">Kali desktops at the same time.</param>
public record ServerResponse(long MemoryMb, int DesktopLimit, int DesktopMemoryMb, int DesktopMaxMemoryMb);

[Route("api/v1/server")]
[Authorize(Policies.Teacher)]
public class ServerController(ILabOrchestrator orchestrator, IOptions<DesktopOptions> desktops) : ApiController
{
    /// <summary>What a teacher needs to estimate if a session fits on this server.</summary>
    [HttpGet]
    public async Task<ServerResponse> Get() => new(await orchestrator.GetTotalMemoryMbAsync(),
        desktops.Value.Max, desktops.Value.UsualMemoryMb, desktops.Value.MemoryMb);
}
