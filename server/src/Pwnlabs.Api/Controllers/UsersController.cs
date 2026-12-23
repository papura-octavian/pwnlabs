using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Labs.Dtos;

namespace Pwnlabs.Api.Controllers;

[ApiController]
[Route("api/v1/users")]
[Authorize]
public class UsersController : ControllerBase
{
    private readonly ILabService _labService;

    public UsersController(ILabService labService)
    {
        _labService = labService;
    }

    [HttpGet("me")]
    public IActionResult GetMe()
    {
        return Ok(new
        {
            Id = User.FindFirstValue("sub"),
            Username = User.FindFirstValue("username"),
            Email = User.FindFirstValue("email"),
            Role = User.FindFirstValue("role"),
            FullName = User.FindFirstValue("fullName")
        });
    }

    [HttpGet("me/solves")]
    public async Task<ActionResult<List<string>>> GetMySolves()
    {
        var userId = Guid.Parse(User.FindFirstValue("sub")!);
        var solves = await _labService.GetMySolvedRoomsAsync(userId);
        return Ok(solves);
    }

    // The caller's progress in one room: which flags they found, kept across labs.
    [HttpGet("me/rooms/{slug}/progress")]
    public async Task<ActionResult<RoomProgressResponse>> GetMyRoomProgress(string slug)
    {
        var userId = Guid.Parse(User.FindFirstValue("sub")!);
        var progress = await _labService.GetMyRoomProgressAsync(userId, slug);
        return Ok(progress);
    }
}
