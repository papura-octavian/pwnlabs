using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pwnlabs.Application.Labs;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using Pwnlabs.Application.Labs.Dtos;
using Pwnlabs.Api.RateLimiting;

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
        var response = await _labService.StartAsync(CurrentUserId, request.RoomSlug);
        return StatusCode(
            StatusCodes.Status201Created,
            response
        );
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

    [HttpPost("{labId:guid}/flag")]
    [EnableRateLimiting(AttemptLimits.FlagPolicy)]
    public async Task<ActionResult<SubmitFlagResponse>> SubmitFlag(Guid labId, SubmitFlagRequest request)
    {
        var response = await _labService.SubmitFlagAsync(CurrentUserId, labId, request.Flag);
        return Ok(response);
    }
}
