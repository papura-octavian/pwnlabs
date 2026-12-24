using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;

namespace Pwnlabs.Application.Auth;

public static class Owner
{
    /// <summary>Asked from the database and not from the token, so a teacher who gave the server away loses it at once.</summary>
    public static async Task RequireOwnerAsync(this IUserRepository users, Guid teacherId)
    {
        if ((await users.GetOwnerAsync())?.Id != teacherId) throw new ForbiddenException("Only the owner of this server can do this.");
    }
}
