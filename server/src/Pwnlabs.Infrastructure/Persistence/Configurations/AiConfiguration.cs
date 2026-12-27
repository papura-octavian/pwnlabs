using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Infrastructure.Persistence.Configurations;

public class TeacherAiKeyConfiguration : IEntityTypeConfiguration<TeacherAiKey>
{
    public void Configure(EntityTypeBuilder<TeacherAiKey> builder)
    {
        builder.HasKey(k => k.TeacherId);
        builder.Property(k => k.TeacherId).ValueGeneratedNever();
        builder.Property(k => k.Address).HasMaxLength(300);
        builder.Property(k => k.LockedKey).HasMaxLength(1000);
        builder.Property(k => k.KeyEnding).HasMaxLength(4);
        builder.Property(k => k.Model).HasMaxLength(100);
        builder.HasOne<User>().WithOne().HasForeignKey<TeacherAiKey>(k => k.TeacherId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class AiUseConfiguration : IEntityTypeConfiguration<AiUse>
{
    public void Configure(EntityTypeBuilder<AiUse> builder)
    {
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).ValueGeneratedNever();
        // One row for a day, also outside a session.
        builder.HasIndex(u => new { u.TeacherId, u.UserId, u.SessionId, u.Day }).IsUnique().AreNullsDistinct(false);
        builder.HasIndex(u => new { u.SessionId, u.UserId });
        builder.HasOne<User>().WithMany().HasForeignKey(u => u.TeacherId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(u => u.UserId).OnDelete(DeleteBehavior.Cascade);
        // The teacher still sees how much was used after a session is deleted.
        builder.HasOne<Session>().WithMany().HasForeignKey(u => u.SessionId).OnDelete(DeleteBehavior.Cascade);
    }
}
