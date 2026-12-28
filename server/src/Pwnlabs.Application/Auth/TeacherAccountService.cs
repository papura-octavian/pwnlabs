using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Groups;
using Pwnlabs.Application.Server;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Auth;

public record TeacherAccount(Guid Id, string Name, string? Email, bool IsOwner, DateTime? LastLoginAt, bool IsClosed);

public record PendingInvitation(Guid Id, string Name, DateTime ExpiresAt);

public record TeacherAccounts(List<TeacherAccount> Teachers, List<PendingInvitation> Invitations);

/// <param name="Token">Shown once: the server keeps only its hash.</param>
public record NewInvitation(Guid Id, string Name, DateTime ExpiresAt, string Token);

/// <param name="Password">Shown once: the server keeps only its hash.</param>
public record NewTeacherPassword(string Name, string Email, string Password);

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

    /// <summary>For whoever works on the server itself (pwnlabs password), never for a page: it asks for no account.</summary>
    /// <param name="email">Null for the owner.</param>
    Task<NewTeacherPassword> NewPasswordAsync(string? email);
}

/// <summary>What the owner does with the accounts of the teachers. It never shows their groups, students or results.</summary>
public class TeacherAccountService(
    IUserRepository users,
    IInvitationRepository invitations,
    IRefreshTokenRepository refreshTokens,
    ITokenService tokens,
    IPasswordHasher passwords,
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

    public async Task<NewTeacherPassword> NewPasswordAsync(string? email)
    {
        var teacher = string.IsNullOrWhiteSpace(email)
            ? await users.GetOwnerAsync() ?? throw new NotFoundException("This pwnlabs has no owner yet. The link that creates the first account is written by: pwnlabs start")
            : await users.GetByEmailAsync(email.Trim().ToLowerInvariant()) ?? throw new NotFoundException($"No teacher has the email {email.Trim()}.");
        if (teacher.ClosedAt is not null) throw new ConflictException("This account is closed. The owner can open it again on the Server page.");

        var password = StudentAccounts.NewPassword();
        teacher.PasswordHash = passwords.Hash(password);
        teacher.MustChangePassword = true;
        await users.SaveChangesAsync();

        // Whoever is signed in with the old password is signed out.
        await refreshTokens.RevokeAllForUserAsync(teacher.Id);
        return new NewTeacherPassword(teacher.DisplayName, teacher.Email ?? "", password);
    }

    // The owner cannot close the own account: the server would be left with nobody to look after it.
    private async Task<User> FindOtherAsync(Guid ownerId, Guid teacherId)
    {
        await users.RequireOwnerAsync(ownerId);
        if (teacherId == ownerId) throw new ConflictException("Make another teacher the owner first.");
        return await users.GetTeacherAsync(teacherId) ?? throw new NotFoundException("Teacher not found.");
    }
}
