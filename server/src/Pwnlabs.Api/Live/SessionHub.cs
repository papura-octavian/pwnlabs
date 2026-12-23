using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Api.Live;

/// <summary>
/// Sends one message, "changed", with the id of the session. The page then loads the session through
/// the normal API, so the rules about who may see what stay in one place.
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
        }

        await base.OnConnectedAsync();
    }

    public static string Teacher(Guid teacherId) => $"teacher:{teacherId}";
    public static string Class(Guid? groupId) => $"class:{groupId}";
}

public class SessionNotifier(IHubContext<SessionHub> hub) : ISessionNotifier
{
    public Task ChangedAsync(Session session) =>
        hub.Clients.Groups(SessionHub.Teacher(session.Group!.TeacherId), SessionHub.Class(session.GroupId))
            .SendAsync("changed", session.Id);
}
