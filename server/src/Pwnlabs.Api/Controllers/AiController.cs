using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pwnlabs.Api.Startup;
using Pwnlabs.Application.Ai;

namespace Pwnlabs.Api.Controllers;

/// <summary>Where the AI answers of a teacher's rooms come from. The key goes in and never comes out.</summary>
[Route("api/v1/ai")]
[Authorize(Policies.Teacher)]
public class AiController(ITeacherAiService ai) : ApiController
{
    [HttpGet]
    public Task<TeacherAi> Get() => ai.GetAsync(CurrentUserId);

    [HttpPost("key/check")]
    public Task<AiKeyModels> Check(AiKeyRequest request, CancellationToken ct) => ai.CheckAsync(CurrentUserId, request, ct);

    [HttpPut("key")]
    public async Task<IActionResult> Save(SaveAiKeyRequest request, CancellationToken ct)
    {
        await ai.SaveAsync(CurrentUserId, request, ct);
        return NoContent();
    }

    [HttpDelete("key")]
    public async Task<IActionResult> Remove()
    {
        await ai.RemoveAsync(CurrentUserId);
        return NoContent();
    }

    [HttpPost("use-server")]
    public async Task<IActionResult> UseServer()
    {
        await ai.UseServerAsync(CurrentUserId);
        return NoContent();
    }
}
