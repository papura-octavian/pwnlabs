using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Abstractions;

public interface IRefreshTokenRepository
{
    void Add(RefreshToken token);
    Task<RefreshToken?> GetByHashAsync(string tokenHash);
    Task RevokeAllForUserAsync(Guid userId);

    /// <summary>A device of this user is signed in, and used pwnlabs since then.</summary>
    Task<bool> IsSignedInAsync(Guid userId, DateTime usedSince);

    /// <summary>Signs out every device of these users except the one each of them used last.</summary>
    /// <param name="sameBrowser">Tokens given this close to the last one belong to tabs of the same browser.</param>
    Task KeepNewestAsync(IReadOnlyCollection<Guid> userIds, TimeSpan sameBrowser);
    Task DeleteExpiredAsync(DateTime now);
    Task SaveChangesAsync();
}