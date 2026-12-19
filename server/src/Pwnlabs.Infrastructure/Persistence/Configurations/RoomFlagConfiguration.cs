using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Infrastructure.Persistence.Configurations;

public class RoomFlagConfiguration : IEntityTypeConfiguration<RoomFlag>
{
    public void Configure(EntityTypeBuilder<RoomFlag> builder)
    {
        // Primary key. The id is set in code (Guid.CreateVersion7), never by the database.
        // Telling EF so matters: the catalogue sync adds new flags to a room that is already
        // loaded, and EF would otherwise take a flag with an id for an existing row (UPDATE).
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id)
            .ValueGeneratedNever();

        // Key (unique inside a room; the catalogue sync matches flags by it)
        builder.Property(f => f.Key)
            .IsRequired()
            .HasMaxLength(32);

        builder.HasIndex(f => new { f.RoomId, f.Key })
            .IsUnique();

        builder.Property(f => f.Title)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(f => f.Hint)
            .IsRequired()
            .HasMaxLength(500);

        // Room relation: the flags are part of the room.
        builder.HasOne(f => f.Room)
            .WithMany(r => r.Flags)
            .HasForeignKey(f => f.RoomId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
