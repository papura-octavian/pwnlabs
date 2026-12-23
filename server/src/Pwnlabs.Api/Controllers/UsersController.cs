using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Labs.Dtos;
using Pwnlabs.Application.Themes;

namespace Pwnlabs.Api.Controllers;

[ApiController]
[Route("api/v1/users")]
[Authorize]
public class UsersController : ControllerBase
{
    private readonly ILabService _labService;
    private readonly IThemeService _themes;

    public UsersController(ILabService labService, IThemeService themes)
    {
        _labService = labService;
        _themes = themes;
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

    // The colours of the platform for this account. 204 while the user has not picked any.
    [HttpGet("me/theme")]
    public async Task<ActionResult<ThemeDto?>> GetMyTheme() =>
        await _themes.GetAsync(Guid.Parse(User.FindFirstValue("sub")!));

    [HttpPut("me/theme")]
    public async Task<IActionResult> SaveMyTheme(ThemeDto theme)
    {
        await _themes.SaveAsync(Guid.Parse(User.FindFirstValue("sub")!), theme);
        return NoContent();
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
