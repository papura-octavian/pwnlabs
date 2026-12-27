using Microsoft.EntityFrameworkCore;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Infrastructure.Persistence;

public class PwnlabsDbContext : DbContext
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<Group> Groups => Set<Group>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<SessionEvent> SessionEvents => Set<SessionEvent>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<LabInstance> LabInstances => Set<LabInstance>();
    public DbSet<Desktop> Desktops => Set<Desktop>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<InstalledRoom> InstalledRooms => Set<InstalledRoom>();
    public DbSet<TeacherAiKey> TeacherAiKeys => Set<TeacherAiKey>();
    public DbSet<AiUse> AiUses => Set<AiUse>();
    public DbSet<StarredRoom> StarredRooms => Set<StarredRoom>();
    public DbSet<Solve> Solves => Set<Solve>();
    public DbSet<RoomFlag> RoomFlags => Set<RoomFlag>();
    public DbSet<LabFlag> LabFlags => Set<LabFlag>();
    public DbSet<ServerSettings> ServerSettings => Set<ServerSettings>();
    public DbSet<FlagCapture> FlagCaptures => Set<FlagCapture>();
    public PwnlabsDbContext(DbContextOptions<PwnlabsDbContext> options) : base(options) {}

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PwnlabsDbContext).Assembly);
    }
}
