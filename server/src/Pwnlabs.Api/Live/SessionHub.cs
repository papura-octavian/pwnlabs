using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Ai;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Api.Live;

/// <summary>
/// Sends "changed" with the id of the session. The page then loads the session through the normal API,
/// so the rules about who may see what stay in one place. A message from the teacher is the exception:
/// the whole class may read it and it is shown at once, so "message" carries its text. So is "answers", the AI answers one
/// student got: they change too often to load the session each time.
/// </summary>
[Authorize]
public class SessionHub(IUserRepository users) : Hub
{
    public override async Task OnConnectedAsync()
    {
        var user = await users.GetByIdAsync(Guid.Parse(Context.User!.FindFirstValue("sub")!));
        if (user is not null)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, user.Role == UserRole.Teacher ? Teacher(user.Id) : Class(user.GroupId));
            if (user.Role == UserRole.Student) await Groups.AddToGroupAsync(Context.ConnectionId, Student(user.Id));
        }

        await base.OnConnectedAsync();
    }

    public static string Teacher(Guid teacherId) => $"teacher:{teacherId}";
    public static string Student(Guid studentId) => $"student:{studentId}";
    public static string Class(Guid? groupId) => $"class:{groupId}";
}

public class SessionNotifier(IHubContext<SessionHub> hub) : ISessionNotifier
{
    public Task ChangedAsync(Session session) =>
        hub.Clients.Groups(SessionHub.Teacher(session.Group!.TeacherId), SessionHub.Class(session.GroupId))
            .SendAsync("changed", session.Id);

    public Task MessageAsync(Session session, SessionHint hint) =>
        hub.Clients.Group(SessionHub.Class(session.GroupId))
            .SendAsync("message", new { hint.Id, SessionName = session.Name, hint.Text });

    public Task AnswersAsync(Guid studentId, Guid sessionId, AiAnswers answers) =>
        hub.Clients.Group(SessionHub.Student(studentId)).SendAsync("answers", new { SessionId = sessionId, answers.Used, answers.Limit });
}
