using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Infrastructure.Persistence.Configurations;

public class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Name).IsRequired().HasMaxLength(80);
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(16);
        builder.HasOne(s => s.Group).WithMany().HasForeignKey(s => s.GroupId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(s => s.Rooms).WithOne().HasForeignKey(r => r.SessionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(s => s.Extensions).WithOne().HasForeignKey(e => e.SessionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(s => s.Hints).WithOne().HasForeignKey(h => h.SessionId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class SessionRoomConfiguration : IEntityTypeConfiguration<SessionRoom>
{
    public void Configure(EntityTypeBuilder<SessionRoom> builder)
    {
        builder.HasKey(r => new { r.SessionId, r.RoomId });
        builder.HasOne(r => r.Room).WithMany().HasForeignKey(r => r.RoomId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class SessionExtensionConfiguration : IEntityTypeConfiguration<SessionExtension>
{
    public void Configure(EntityTypeBuilder<SessionExtension> builder)
    {
        builder.HasKey(e => new { e.SessionId, e.StudentId });
        builder.HasOne<User>().WithMany().HasForeignKey(e => e.StudentId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class SessionHintConfiguration : IEntityTypeConfiguration<SessionHint>
{
    public void Configure(EntityTypeBuilder<SessionHint> builder)
    {
        builder.HasKey(h => h.Id);

        // The key is set in code; without this EF takes a hint added to a loaded session for an existing row.
        builder.Property(h => h.Id).ValueGeneratedNever();
        builder.Property(h => h.Text).IsRequired().HasMaxLength(500);
    }
}

public class SessionEventConfiguration : IEntityTypeConfiguration<SessionEvent>
{
    public void Configure(EntityTypeBuilder<SessionEvent> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Type).HasConversion<string>().HasMaxLength(16);
        builder.Property(e => e.Detail).HasMaxLength(200);
        builder.HasIndex(e => new { e.SessionId, e.StudentId, e.At });
        builder.HasOne<Session>().WithMany().HasForeignKey(e => e.SessionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(e => e.StudentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(e => e.Room).WithMany().HasForeignKey(e => e.RoomId).OnDelete(DeleteBehavior.SetNull);
    }
}
