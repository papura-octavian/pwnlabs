using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pwnlabs.Api.Startup;
using Pwnlabs.Application.Rooms.Store;

namespace Pwnlabs.Api.Controllers;

public record InstallRequest([Required, MinLength(1), MaxLength(100)] List<string> Slugs);

/// <summary>Rooms ready to install.</summary>
[Route("api/v1/store")]
[Authorize(Policies.Teacher)]
public class StoreController(IStoreService store) : ApiController
{
    [HttpGet]
    public Task<StoreResponse> Get(CancellationToken ct) => store.GetAsync(CurrentUserId, refresh: false, ct);

    /// <summary>Reads the list again from its source.</summary>
    [HttpPost("check")]
    public Task<StoreResponse> Check(CancellationToken ct) => store.GetAsync(CurrentUserId, refresh: true, ct);

    [HttpGet("{slug}")]
    public Task<StoreRoomResponse> GetRoom(string slug, CancellationToken ct) => store.GetRoomAsync(CurrentUserId, slug, ct);

    /// <summary>Installs rooms or updates them. The answer has a reason for each one that could not start.</summary>
    [HttpPost("install")]
    public async Task<ActionResult<List<InstallResponse>>> Install(InstallRequest request, CancellationToken ct) =>
        Accepted(await store.InstallAsync(CurrentUserId, request.Slugs, ct));

    /// <summary>Takes a room out of the teacher's rooms. Sessions that use it keep it.</summary>
    [HttpDelete("{slug}")]
    public async Task<IActionResult> Remove(string slug)
    {
        await store.RemoveAsync(CurrentUserId, slug);
        return NoContent();
    }

    /// <summary>Open to everybody, because the browser asks for a picture without the token. It shows only the first page of a room.</summary>
    [HttpGet("{slug}/image")]
    [AllowAnonymous]
    [ResponseCache(Duration = 86400)]
    public async Task<IActionResult> GetImage(string slug, CancellationToken ct) =>
        await store.GetImageAsync(slug, ct) is { } image ? File(image, "image/webp") : NotFound();
}
