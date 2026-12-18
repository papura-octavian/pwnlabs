using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pwnlabs.Application.Labs;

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
            Role = User.FindFirstValue("role")
        });
    }

    [HttpGet("me/solves")]
    public async Task<ActionResult<List<string>>> GetMySolves()
    {
        var userId = Guid.Parse(User.FindFirstValue("sub")!);
        var solves = await _labService.GetMySolvedRoomsAsync(userId);
        return Ok(solves);
    }
}
