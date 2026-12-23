using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Pwnlabs.Api.Startup;
using Pwnlabs.Application.Rooms;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Application.Rooms.Dtos;

namespace Pwnlabs.Api.Controllers;

[Route("api/v1/rooms")]
[Authorize(Policies.Teacher)] // students see the rooms of their sessions only
public class RoomsController : ApiController
{
    private readonly IRoomService _roomService;

    public RoomsController(IRoomService roomService)
    {
        _roomService = roomService;
    }

    [HttpGet]
    public async Task<ActionResult<List<RoomResponse>>> GetAll()
    {
        var response = await _roomService.GetAllAsync(CurrentUserId);

        return Ok(response);
    }

    [HttpGet("{slug}")]
    public async Task<ActionResult<RoomResponse>> GetBySlug(string slug)
    {
        var response = await _roomService.GetBySlugAsync(slug, CurrentUserId);

        return Ok(response);
    }

    /// <summary>The slugs of the rooms this teacher gave a star.</summary>
    [HttpGet("starred")]
    public Task<List<string>> GetStarred() => _roomService.GetStarredAsync(CurrentUserId);

    [HttpPut("{slug}/star")]
    public Task<IActionResult> Star(string slug) => SetStar(slug, true);

    [HttpDelete("{slug}/star")]
    public Task<IActionResult> Unstar(string slug) => SetStar(slug, false);

    private async Task<IActionResult> SetStar(string slug, bool starred)
    {
        await _roomService.SetStarAsync(slug, CurrentUserId, starred);
        return NoContent();
    }
}
