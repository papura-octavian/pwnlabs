using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Infrastructure.Persistence.Configurations;

public class SolveConfiguration : IEntityTypeConfiguration<Solve>
{
    public void Configure(EntityTypeBuilder<Solve> builder)
    {
        // Primary key
        builder.HasKey(s => s.Id);

        // One solve per room per user in a session (and one outside sessions)
        builder.HasIndex(s => new { s.UserId, s.RoomId, s.SessionId })
            .IsUnique()
            .AreNullsDistinct(false);

        // Session relation: results are part of the session.
        builder.HasOne(s => s.Session)
            .WithMany()
            .HasForeignKey(s => s.SessionId)
            .OnDelete(DeleteBehavior.Cascade);

        // User relation
        builder.HasOne(s => s.User)
            .WithMany()
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // Room relation
        builder.HasOne(s => s.Room)
            .WithMany()
            .HasForeignKey(s => s.RoomId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
