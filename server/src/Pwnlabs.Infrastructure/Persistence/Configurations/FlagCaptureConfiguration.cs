using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Infrastructure.Persistence.Configurations;

public class FlagCaptureConfiguration : IEntityTypeConfiguration<FlagCapture>
{
    public void Configure(EntityTypeBuilder<FlagCapture> builder)
    {
        // Primary key
        builder.HasKey(c => c.Id);

        // A user finds each flag at most once
        builder.HasIndex(c => new { c.UserId, c.RoomFlagId })
            .IsUnique();

        // User relation
        builder.HasOne(c => c.User)
            .WithMany()
            .HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // Room flag relation
        builder.HasOne(c => c.RoomFlag)
            .WithMany()
            .HasForeignKey(c => c.RoomFlagId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
