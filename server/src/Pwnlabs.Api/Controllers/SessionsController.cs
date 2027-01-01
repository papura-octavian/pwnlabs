using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pwnlabs.Api.Startup;
using Pwnlabs.Application.Sessions;

namespace Pwnlabs.Api.Controllers;

/// <summary>Sessions as their teacher sees them.</summary>
[Route("api/v1/sessions")]
[Authorize(Policies.Teacher)]
public class SessionsController(ISessionService sessions, ISessionCheckService checks) : ApiController
{
    [HttpGet]
    public Task<List<SessionSummary>> GetAll() => sessions.GetAllAsync(CurrentUserId);

    [HttpPost]
    public async Task<ActionResult<SessionSummary>> Create(SessionRequest request) =>
        StatusCode(StatusCodes.Status201Created, await sessions.CreateAsync(CurrentUserId, request));

    [HttpGet("{sessionId:guid}")]
    public Task<SessionBoard> Get(Guid sessionId) => sessions.GetBoardAsync(CurrentUserId, sessionId);

    [HttpDelete("{sessionId:guid}")]
    public Task<IActionResult> Delete(Guid sessionId) => Done(sessions.DeleteAsync(CurrentUserId, sessionId));

    [HttpGet("{sessionId:guid}/check")]
    public Task<ServerCheck> Check(Guid sessionId, CancellationToken ct) => checks.CheckAsync(CurrentUserId, sessionId, ct);

    /// <summary>The AI models of rooms a teacher thinks of putting in a session.</summary>
    [HttpPost("ai-check")]
    public async Task<ActionResult<SessionAi?>> CheckAi(AiCheckRequest request, CancellationToken ct) =>
        new JsonResult(await checks.CheckAiAsync(CurrentUserId, request.Rooms, ct));

    [HttpPut("{sessionId:guid}/desktop")]
    public Task<IActionResult> SetDesktop(Guid sessionId, DesktopRequest request) => Done(sessions.SetDesktopAsync(CurrentUserId, sessionId, request.On));

    [HttpPut("{sessionId:guid}/ai-answers")]
    public Task<IActionResult> SetAiAnswers(Guid sessionId, AiAnswersRequest request) => Done(sessions.SetAiAnswersAsync(CurrentUserId, sessionId, request.AnswersEach));

    [HttpGet("{sessionId:guid}/students/{studentId:guid}/log")]
    public Task<List<LogEntry>> GetLog(Guid sessionId, Guid studentId) => sessions.GetLogAsync(CurrentUserId, sessionId, studentId);

    [HttpPost("{sessionId:guid}/open")]
    public Task<IActionResult> Open(Guid sessionId) => Done(sessions.OpenAsync(CurrentUserId, sessionId));

    [HttpPost("{sessionId:guid}/pause")]
    public Task<IActionResult> Pause(Guid sessionId) => Done(sessions.PauseAsync(CurrentUserId, sessionId));

    [HttpPost("{sessionId:guid}/resume")]
    public Task<IActionResult> Resume(Guid sessionId) => Done(sessions.ResumeAsync(CurrentUserId, sessionId));

    [HttpPost("{sessionId:guid}/close")]
    public Task<IActionResult> Close(Guid sessionId) => Done(sessions.CloseAsync(CurrentUserId, sessionId));

    [HttpPost("{sessionId:guid}/extend")]
    public Task<IActionResult> Extend(Guid sessionId, ExtendRequest request) => Done(sessions.ExtendAsync(CurrentUserId, sessionId, request));

    [HttpPost("{sessionId:guid}/labs/extend")]
    public Task<IActionResult> ExtendLabs(Guid sessionId, ExtendLabsRequest request) => Done(sessions.ExtendLabsAsync(CurrentUserId, sessionId, request.LabId));

    [HttpPost("{sessionId:guid}/hints")]
    public Task<IActionResult> SendHint(Guid sessionId, HintRequest request) => Done(sessions.SendHintAsync(CurrentUserId, sessionId, request.Text));

    private async Task<IActionResult> Done(Task work)
    {
        await work;
        return NoContent();
    }
}

/// <summary>The same sessions as a student of the group sees them.</summary>
[Route("api/v1/my-sessions")]
[Authorize(Policies.Student)]
public class MySessionsController(ISessionService sessions) : ApiController
{
    [HttpGet]
    public Task<List<StudentSession>> GetAll() => sessions.GetForStudentAsync(CurrentUserId);

    [HttpGet("{sessionId:guid}")]
    public Task<StudentSession> Get(Guid sessionId) => sessions.GetForStudentAsync(CurrentUserId, sessionId);

    [HttpGet("{sessionId:guid}/rooms/{slug}")]
    public Task<StudentSessionRoom> GetRoom(Guid sessionId, string slug) => sessions.GetRoomForStudentAsync(CurrentUserId, sessionId, slug);
}
