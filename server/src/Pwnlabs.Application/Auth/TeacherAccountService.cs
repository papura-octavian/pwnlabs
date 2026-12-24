using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Server;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Auth;

public record TeacherAccount(Guid Id, string Name, string? Email, bool IsOwner, DateTime? LastLoginAt, bool IsClosed);

public record PendingInvitation(Guid Id, string Name, DateTime ExpiresAt);

public record TeacherAccounts(List<TeacherAccount> Teachers, List<PendingInvitation> Invitations);

/// <param name="Token">Shown once: the server keeps only its hash.</param>
public record NewInvitation(Guid Id, string Name, DateTime ExpiresAt, string Token);

public record InvitationRequest
{
    [Required]
    [StringLength(100)]
    public string Name { get; init; } = string.Empty;
}

public interface ITeacherAccountService
{
    Task<TeacherAccounts> GetAsync(Guid ownerId);
    Task<NewInvitation> InviteAsync(Guid ownerId, InvitationRequest request);
    Task CancelInvitationAsync(Guid ownerId, Guid invitationId);
    Task CloseAsync(Guid ownerId, Guid teacherId);
    Task OpenAsync(Guid ownerId, Guid teacherId);
    Task MakeOwnerAsync(Guid ownerId, Guid teacherId);
}

/// <summary>What the owner does with the accounts of the teachers. It never shows their groups, students or results.</summary>
public class TeacherAccountService(
    IUserRepository users,
    IInvitationRepository invitations,
    IRefreshTokenRepository refreshTokens,
    ITokenService tokens,
    IOptions<ServerOptions> options) : ITeacherAccountService
{
    public async Task<TeacherAccounts> GetAsync(Guid ownerId)
    {
        await users.RequireOwnerAsync(ownerId);

        var teachers = (await users.GetTeachersAsync()).OrderByDescending(t => t.IsOwner).ThenBy(t => t.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(t => new TeacherAccount(t.Id, t.DisplayName, t.Email, t.IsOwner, t.LastLoginAt, t.ClosedAt is not null)).ToList();
        var pending = (await invitations.GetAllAsync(DateTime.UtcNow)).Select(i => new PendingInvitation(i.Id, i.Name, i.ExpiresAt)).ToList();
        return new TeacherAccounts(teachers, pending);
    }

    public async Task<NewInvitation> InviteAsync(Guid ownerId, InvitationRequest request)
    {
        await users.RequireOwnerAsync(ownerId);
        await invitations.DeleteExpiredAsync(DateTime.UtcNow);

        var token = InvitationTokens.New();
        var invitation = new Invitation
        {
            Name = request.Name.Trim(),
            TokenHash = tokens.HashToken(token),
            ExpiresAt = DateTime.UtcNow.AddDays(options.Value.InvitationDays)
        };
        invitations.Add(invitation);
        await invitations.SaveChangesAsync();
        return new NewInvitation(invitation.Id, invitation.Name, invitation.ExpiresAt, token);
    }

    public async Task CancelInvitationAsync(Guid ownerId, Guid invitationId)
    {
        await users.RequireOwnerAsync(ownerId);
        invitations.Remove(await invitations.GetAsync(invitationId) ?? throw new NotFoundException("This invitation was used or cancelled."));
        await invitations.SaveChangesAsync();
    }

    public async Task CloseAsync(Guid ownerId, Guid teacherId)
    {
        var teacher = await FindOtherAsync(ownerId, teacherId);
        teacher.ClosedAt ??= DateTime.UtcNow;
        await users.SaveChangesAsync();
        await refreshTokens.RevokeAllForUserAsync(teacher.Id);
    }

    public async Task OpenAsync(Guid ownerId, Guid teacherId)
    {
        (await FindOtherAsync(ownerId, teacherId)).ClosedAt = null;
        await users.SaveChangesAsync();
    }

    public async Task MakeOwnerAsync(Guid ownerId, Guid teacherId)
    {
        var teacher = await FindOtherAsync(ownerId, teacherId);
        if (teacher.ClosedAt is not null) throw new ConflictException("This account is closed. Open it again first.");
        await users.MoveOwnerAsync(ownerId, teacher.Id);
    }

    // The owner cannot close the own account: the server would be left with nobody to look after it.
    private async Task<User> FindOtherAsync(Guid ownerId, Guid teacherId)
    {
        await users.RequireOwnerAsync(ownerId);
        if (teacherId == ownerId) throw new ConflictException("Make another teacher the owner first.");
        return await users.GetTeacherAsync(teacherId) ?? throw new NotFoundException("Teacher not found.");
    }
}
