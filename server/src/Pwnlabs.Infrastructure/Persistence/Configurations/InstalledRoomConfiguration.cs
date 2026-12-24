using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Infrastructure.Persistence.Configurations;

public class InstalledRoomConfiguration : IEntityTypeConfiguration<InstalledRoom>
{
    public void Configure(EntityTypeBuilder<InstalledRoom> builder)
    {
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.AiModel).HasMaxLength(100);
        builder.Property(i => i.NextAiModel).HasMaxLength(100);
        builder.HasIndex(i => new { i.TeacherId, i.RoomId }).IsUnique();
        builder.HasOne<User>().WithMany().HasForeignKey(i => i.TeacherId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(i => i.Room).WithMany().HasForeignKey(i => i.RoomId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(i => i.Next).WithMany().HasForeignKey(i => i.NextRoomId).OnDelete(DeleteBehavior.SetNull);
    }
}
