using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Pwnlabs.Api.Startup;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Rooms.Teacher;

namespace Pwnlabs.Api.Controllers;

/// <summary>Rooms a teacher made. The list also has the ones from the store that are still being installed.</summary>
[Route("api/v1/my-rooms")]
[Authorize(Policies.Teacher)]
public class MyRoomsController(ITeacherRoomService rooms, IRoomPackageReader packages, IOptions<TeacherRoomOptions> options) : ApiController
{
    private const long HardLimit = 512L * 1024 * 1024;

    [HttpGet]
    public Task<List<TeacherRoomResponse>> GetAll() => rooms.GetAllAsync(CurrentUserId);

    [HttpGet("template")]
    public async Task<IActionResult> GetTemplate(CancellationToken ct) =>
        File(await packages.GetTemplateAsync(ct), "application/zip", "pwnlabs-room-template.zip");

    [HttpPost]
    [RequestSizeLimit(HardLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = HardLimit)]
    public Task<ActionResult<TeacherRoomResponse>> Upload(IFormFile file, CancellationToken ct) => ReceiveAsync(file, null, ct);

    [HttpPut("{slug}")]
    [RequestSizeLimit(HardLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = HardLimit)]
    public Task<ActionResult<TeacherRoomResponse>> Replace(string slug, IFormFile file, CancellationToken ct) => ReceiveAsync(file, slug, ct);

    [HttpPost("{slug}/test")]
    public async Task<IActionResult> TestAgain(string slug)
    {
        await rooms.TestAgainAsync(CurrentUserId, slug);
        return Accepted();
    }

    [HttpDelete("{slug}")]
    public async Task<IActionResult> Delete(string slug)
    {
        await rooms.DeleteAsync(CurrentUserId, slug);
        return NoContent();
    }

    private async Task<ActionResult<TeacherRoomResponse>> ReceiveAsync(IFormFile file, string? slug, CancellationToken ct)
    {
        if (file.Length > options.Value.MaxUploadMb * 1024L * 1024L)
        {
            throw new ConflictException($"The file is larger than {options.Value.MaxUploadMb} MB.");
        }

        await using var zip = file.OpenReadStream();
        return Accepted(await rooms.UploadAsync(CurrentUserId, zip, slug, ct));
    }
}
