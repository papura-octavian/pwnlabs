using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Pwnlabs.Api.Startup;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Rooms;
using Pwnlabs.Application.Rooms.Models;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Application.Rooms.Dtos;

namespace Pwnlabs.Api.Controllers;

/// <param name="WithKey">Through the API key of the teacher.</param>
/// <param name="Anyway">Use the model although the room could not be solved with it.</param>
public record ChangeModelRequest([Required, MaxLength(100)] string Model, bool WithKey = false, bool Anyway = false);

[Route("api/v1/rooms")]
[Authorize(Policies.Teacher)] // students see the rooms of their sessions only
public class RoomsController : ApiController
{
    private readonly IRoomService _roomService;
    private readonly IRoomModelService _models;

    public RoomsController(IRoomService roomService, IRoomModelService models)
    {
        _roomService = roomService;
        _models = models;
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

    /// <summary>The AI model this teacher uses in a room of the store, and the ones they can choose.</summary>
    [HttpGet("{slug}/model")]
    public Task<RoomModelResponse> GetModel(string slug, CancellationToken ct) => _models.GetAsync(CurrentUserId, slug, ct);

    /// <summary>Changes it. The room is solved with the new one first, in the background.</summary>
    [HttpPut("{slug}/model")]
    public async Task<IActionResult> ChangeModel(string slug, ChangeModelRequest request, CancellationToken ct)
    {
        await _models.ChangeAsync(CurrentUserId, slug, new ChosenModel(request.Model, request.WithKey), request.Anyway, ct);
        return Accepted();
    }

    /// <summary>Keeps the old model after a test that failed.</summary>
    [HttpDelete("{slug}/model/test")]
    public async Task<IActionResult> KeepModel(string slug)
    {
        await _models.KeepAsync(CurrentUserId, slug);
        return NoContent();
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
