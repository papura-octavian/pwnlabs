using Microsoft.EntityFrameworkCore;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Infrastructure.Persistence.Repositories;

public class DesktopRepository(PwnlabsDbContext db) : IDesktopRepository
{
    public void Add(Desktop desktop) => db.Desktops.Add(desktop);
    public void Remove(Desktop desktop) => db.Desktops.Remove(desktop);
    public Task<Desktop?> GetByUserAsync(Guid userId) => db.Desktops.FirstOrDefaultAsync(d => d.UserId == userId);
    public Task<List<Desktop>> GetAllAsync(Guid? sessionId = null) =>
        db.Desktops.Where(d => sessionId == null || d.SessionId == sessionId).ToListAsync();
    public Task<int> CountAsync() => db.Desktops.CountAsync();
    public Task SaveChangesAsync() => db.SaveChangesAsync();
}
