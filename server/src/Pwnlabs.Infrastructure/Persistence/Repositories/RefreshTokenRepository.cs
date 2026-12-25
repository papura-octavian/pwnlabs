using Microsoft.EntityFrameworkCore;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Infrastructure.Persistence.Repositories;
public class RefreshTokenRepository : IRefreshTokenRepository
{
    private readonly PwnlabsDbContext _db;

    public RefreshTokenRepository(PwnlabsDbContext db)
    {
        _db = db;
    }

    public void Add(RefreshToken token)
    {
        _db.RefreshTokens.Add(token);
    }

    public async Task SaveChangesAsync()
    {
        await _db.SaveChangesAsync();
    }

    public async Task<RefreshToken?> GetByHashAsync(string tokenHash)
    {
        return await _db.RefreshTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash);
    }

    // Also the tokens exchanged a moment ago, which another tab could still use.
    public async Task RevokeAllForUserAsync(Guid userId)
    {
        await _db.RefreshTokens
            .Where(t => t.UserId == userId && (t.RevokedAt == null || t.ReplacedAt != null))
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.RevokedAt, t => t.RevokedAt ?? DateTime.UtcNow)
                .SetProperty(t => t.ReplacedAt, (DateTime?)null));
    }

    // A page in use gets a new token each time its access token ends, so the date of the token says when it was used.
    public Task<bool> IsSignedInAsync(Guid userId, DateTime usedSince) =>
        _db.RefreshTokens.AnyAsync(t => t.UserId == userId && t.RevokedAt == null
            && t.ExpiresAt > DateTime.UtcNow && t.CreatedAt >= usedSince);

    public Task KeepNewestAsync(IReadOnlyCollection<Guid> userIds, TimeSpan sameBrowser) =>
        _db.RefreshTokens
            .Where(t => userIds.Contains(t.UserId) && t.RevokedAt == null && _db.RefreshTokens.Any(newer =>
                newer.UserId == t.UserId && newer.RevokedAt == null && newer.CreatedAt > t.CreatedAt + sameBrowser))
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, DateTime.UtcNow));

    public Task DeleteExpiredAsync(DateTime now) =>
        _db.RefreshTokens.Where(t => t.ExpiresAt <= now).ExecuteDeleteAsync();
}