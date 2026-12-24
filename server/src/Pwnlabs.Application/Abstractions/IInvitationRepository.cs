using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Abstractions;

public interface IInvitationRepository
{
    void Add(Invitation invitation);
    void Remove(Invitation invitation);
    Task<Invitation?> GetAsync(Guid id);

    /// <summary>Only an invitation that still works.</summary>
    Task<Invitation?> GetByHashAsync(string tokenHash, DateTime now);
    Task<List<Invitation>> GetAllAsync(DateTime now);
    Task DeleteExpiredAsync(DateTime now);
    Task SaveChangesAsync();
}
