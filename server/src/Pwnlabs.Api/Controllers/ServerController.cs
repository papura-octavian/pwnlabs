using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Pwnlabs.Api.Startup;
using Pwnlabs.Application.Auth;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Application.Server;

namespace Pwnlabs.Api.Controllers;

/// <param name="MemoryMb">The memory the labs and the desktops may use.</param>
/// <param name="LabLimit">Labs at the same time.</param>
/// <param name="DesktopLimit">Kali desktops at the same time.</param>
/// <param name="LabsEach">Labs one student may keep open at the same time.</param>
public record ServerResponse(long MemoryMb, int LabLimit, int DesktopLimit, int DesktopMemoryMb, int DesktopMaxMemoryMb, int LabsEach);

/// <summary>The server itself. Every teacher may read about it; the services let only the owner change something.</summary>
[Route("api/v1/server")]
[Authorize(Policies.Teacher)]
public class ServerController(IServerCapacity capacity, IServerService server, ITeacherAccountService teachers, IOptions<DesktopOptions> desktops) : ApiController
{
    /// <summary>What a teacher needs to estimate if a session fits on this server.</summary>
    [HttpGet]
    public async Task<ServerResponse> Get()
    {
        var limits = await capacity.GetLimitsAsync();
        return new ServerResponse(limits.MemoryMb, limits.LabLimit, limits.DesktopLimit, desktops.Value.UsualMemoryMb, desktops.Value.MemoryMb, limits.LabsEach);
    }

    /// <summary>The Server page. Slower, because it looks at the computer.</summary>
    [HttpGet("details")]
    public Task<ServerDetails> GetDetails(CancellationToken ct) => server.GetAsync(CurrentUserId, ct);

    [HttpPut("settings")]
    public async Task<IActionResult> Save(ServerSettingsRequest request)
    {
        await server.SaveAsync(CurrentUserId, request);
        return NoContent();
    }

    // The name of a model can hold a slash, so it is not a part of the address.
    [HttpDelete("models")]
    public async Task<IActionResult> RemoveModel([FromQuery, Required] string name, CancellationToken ct)
    {
        await server.RemoveModelAsync(CurrentUserId, name, ct);
        return NoContent();
    }

    /// <summary>The AI models another computer has, before the owner uses it.</summary>
    [HttpPost("ai-computer/try")]
    public Task<AiComputerFound> TryComputer(AiComputerRequest request, CancellationToken ct) => server.TryComputerAsync(CurrentUserId, request, ct);

    [HttpPut("ai-computer")]
    public async Task<IActionResult> UseComputer(AiComputerRequest request, CancellationToken ct)
    {
        await server.UseComputerAsync(CurrentUserId, request, ct);
        return NoContent();
    }

    [HttpDelete("ai-computer")]
    public async Task<IActionResult> UseThisServer()
    {
        await server.UseThisServerAsync(CurrentUserId);
        return NoContent();
    }

    [HttpGet("teachers")]
    public Task<TeacherAccounts> GetTeachers() => teachers.GetAsync(CurrentUserId);

    [HttpPost("teachers/{id:guid}/close")]
    public async Task<IActionResult> CloseTeacher(Guid id)
    {
        await teachers.CloseAsync(CurrentUserId, id);
        return NoContent();
    }

    [HttpPost("teachers/{id:guid}/open")]
    public async Task<IActionResult> OpenTeacher(Guid id)
    {
        await teachers.OpenAsync(CurrentUserId, id);
        return NoContent();
    }

    [HttpPost("teachers/{id:guid}/make-owner")]
    public async Task<IActionResult> MakeOwner(Guid id)
    {
        await teachers.MakeOwnerAsync(CurrentUserId, id);
        return NoContent();
    }

    [HttpPost("invitations")]
    public Task<NewInvitation> Invite(InvitationRequest request) => teachers.InviteAsync(CurrentUserId, request);

    [HttpDelete("invitations/{id:guid}")]
    public async Task<IActionResult> CancelInvitation(Guid id)
    {
        await teachers.CancelInvitationAsync(CurrentUserId, id);
        return NoContent();
    }
}
