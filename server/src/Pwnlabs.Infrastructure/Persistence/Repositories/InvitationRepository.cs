using Microsoft.EntityFrameworkCore;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Infrastructure.Persistence.Repositories;

public class InvitationRepository(PwnlabsDbContext db) : IInvitationRepository
{
    public void Add(Invitation invitation) => db.Invitations.Add(invitation);
    public void Remove(Invitation invitation) => db.Invitations.Remove(invitation);
    public Task<Invitation?> GetAsync(Guid id) => db.Invitations.FirstOrDefaultAsync(i => i.Id == id);
    public Task<Invitation?> GetByHashAsync(string tokenHash, DateTime now) =>
        db.Invitations.FirstOrDefaultAsync(i => i.TokenHash == tokenHash && i.ExpiresAt > now);
    public Task<List<Invitation>> GetAllAsync(DateTime now) =>
        db.Invitations.Where(i => i.ExpiresAt > now).OrderBy(i => i.CreatedAt).ToListAsync();
    public Task DeleteExpiredAsync(DateTime now) => db.Invitations.Where(i => i.ExpiresAt <= now).ExecuteDeleteAsync();
    public Task SaveChangesAsync() => db.SaveChangesAsync();
}
