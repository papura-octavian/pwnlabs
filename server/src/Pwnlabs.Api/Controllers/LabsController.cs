using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pwnlabs.Application.Labs;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using Pwnlabs.Application.Labs.Dtos;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Domain.Enums;
using Pwnlabs.Api.RateLimiting;
using Pwnlabs.Api.Startup;

namespace Pwnlabs.Api.Controllers;

[ApiController]
[Route("api/v1/labs")]
[Authorize]
public class LabsController : ControllerBase
{
    private readonly ILabService _labService;
    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue("sub")!);

    public LabsController(ILabService labService)
    {
        _labService = labService;
    }

    [HttpPost]
    public async Task<ActionResult<LabResponse>> Start(StartLabRequest request)
    {
        if (User.IsInRole(nameof(UserRole.Student)) && request.SessionId is null)
        {
            throw new ForbiddenException("Open the room from one of your sessions.");
        }

        var response = await _labService.StartAsync(CurrentUserId, request.RoomSlug, request.SessionId);
        return StatusCode(
            StatusCodes.Status201Created,
            response
        );
    }

    /// <summary>Asked again every few seconds while the student waits. 204: nobody to play against yet.</summary>
    [HttpPost("duel")]
    [Authorize(Policies.Student)]
    public async Task<ActionResult<LabResponse>> JoinDuel(StartLabRequest request)
    {
        if (request.SessionId is null) throw new ForbiddenException("Open the room from one of your sessions.");
        var lab = await _labService.JoinDuelAsync(CurrentUserId, request.RoomSlug, request.SessionId.Value);
        return lab is null ? NoContent() : Ok(lab);
    }

    [HttpDelete("duel")]
    [Authorize(Policies.Student)]
    public IActionResult LeaveDuelQueue()
    {
        _labService.LeaveDuelQueue(CurrentUserId);
        return NoContent();
    }

    [HttpGet]
    public async Task<ActionResult<List<LabResponse>>> GetMine()
    {
        var response = await _labService.GetMyLabsAsync(CurrentUserId);
        return Ok(response);
    }

    [HttpDelete("{labId:guid}")]
    public async Task<IActionResult> Stop(Guid labId)
    {
        await _labService.StopAsync(CurrentUserId, labId);

        return NoContent();
    }

    [HttpPost("{labId:guid}/extend")]
    public Task<LabResponse> Extend(Guid labId) => _labService.ExtendAsync(CurrentUserId, labId);

    [HttpPost("{labId:guid}/flag")]
    [EnableRateLimiting(AttemptLimits.FlagPolicy)]
    public async Task<ActionResult<SubmitFlagResponse>> SubmitFlag(Guid labId, SubmitFlagRequest request)
    {
        var response = await _labService.SubmitFlagAsync(CurrentUserId, labId, request.Flag);
        return Ok(response);
    }
}
