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
public record ServerResponse(long MemoryMb, int LabLimit, int DesktopLimit, int DesktopMemoryMb, int DesktopMaxMemoryMb);

/// <summary>The server itself. Every teacher may read about it; the services let only the owner change something.</summary>
[Route("api/v1/server")]
[Authorize(Policies.Teacher)]
public class ServerController(IServerCapacity capacity, ITeacherAccountService teachers, IOptions<DesktopOptions> desktops) : ApiController
{
    /// <summary>What a teacher needs to estimate if a session fits on this server.</summary>
    [HttpGet]
    public async Task<ServerResponse> Get()
    {
        var limits = await capacity.GetLimitsAsync();
        return new ServerResponse(limits.MemoryMb, limits.LabLimit, limits.DesktopLimit, desktops.Value.UsualMemoryMb, desktops.Value.MemoryMb);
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
