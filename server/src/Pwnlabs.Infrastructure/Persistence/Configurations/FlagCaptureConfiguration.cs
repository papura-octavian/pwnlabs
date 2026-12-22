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

        // A user finds each flag at most once in a session (and once outside sessions)
        builder.HasIndex(c => new { c.UserId, c.RoomFlagId, c.SessionId })
            .IsUnique()
            .AreNullsDistinct(false);

        // Session relation: results are part of the session.
        builder.HasOne(c => c.Session)
            .WithMany()
            .HasForeignKey(c => c.SessionId)
            .OnDelete(DeleteBehavior.Cascade);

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
