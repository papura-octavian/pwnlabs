using Microsoft.EntityFrameworkCore;
using Pwnlabs.Application.Server;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Infrastructure.Persistence.Repositories;

public class ServerSettingsRepository(PwnlabsDbContext db) : IServerSettingsRepository
{
    public async Task<ServerSettings> GetAsync() => await db.ServerSettings.AsNoTracking().FirstOrDefaultAsync() ?? new ServerSettings();

    public async Task SaveAsync(ServerSettings settings)
    {
        var saved = await db.ServerSettings.FindAsync(ServerSettings.OnlyId);
        if (saved is null) db.ServerSettings.Add(settings);
        else db.Entry(saved).CurrentValues.SetValues(settings);
        await db.SaveChangesAsync();
    }
}
