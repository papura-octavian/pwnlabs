using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Infrastructure.Persistence.Configurations;

public class LabFlagConfiguration : IEntityTypeConfiguration<LabFlag>
{
    public void Configure(EntityTypeBuilder<LabFlag> builder)
    {
        // Primary key
        builder.HasKey(f => f.Id);

        // FlagHash (SHA-256 of the generated flag, 64 hex characters; never the flag itself)
        builder.Property(f => f.FlagHash)
            .IsRequired()
            .HasMaxLength(64);

        // One value per room flag in a lab
        builder.HasIndex(f => new { f.LabInstanceId, f.RoomFlagId })
            .IsUnique();

        // Lab relation: the values belong to the lab.
        builder.HasOne(f => f.LabInstance)
            .WithMany(l => l.Flags)
            .HasForeignKey(f => f.LabInstanceId)
            .OnDelete(DeleteBehavior.Cascade);

        // Room flag relation: a flag removed from the manifest takes its lab values with it.
        builder.HasOne(f => f.RoomFlag)
            .WithMany()
            .HasForeignKey(f => f.RoomFlagId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
