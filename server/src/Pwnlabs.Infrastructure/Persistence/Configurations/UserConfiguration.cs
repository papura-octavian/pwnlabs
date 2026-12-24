using Pwnlabs.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Pwnlabs.Infrastructure.Persistence.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        // Primary key
        builder.HasKey(u => u.Id);

        // Username settings
        builder.Property(u => u.Username)
            .IsRequired()
            .HasMaxLength(40);

        // Normalized username settings
        builder.Property(u => u.NormalizedUsername)
            .IsRequired()
            .HasMaxLength(40);

        // Teachers share one list of names; every teacher's students have a list of their own.
        builder.HasIndex(u => u.NormalizedUsername)
            .IsUnique()
            .HasFilter("\"TeacherId\" IS NULL");

        builder.HasIndex(u => new { u.TeacherId, u.NormalizedUsername })
            .IsUnique()
            .HasFilter("\"TeacherId\" IS NOT NULL");

        // Never two owners.
        builder.HasIndex(u => u.IsOwner)
            .IsUnique()
            .HasFilter("\"IsOwner\"");

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(u => u.TeacherId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(u => u.FullName)
            .HasMaxLength(100);
        
        // Email settings
        builder.Property(u => u.Email)
            .HasMaxLength(254);

        builder.HasIndex(u => u.Email)
            .IsUnique();

        // PasswordHash settings
        builder.Property(u => u.PasswordHash)
            .IsRequired();

        // One json column: always read and written as a whole.
        builder.OwnsOne(u => u.Theme, theme => theme.ToJson());

        // enum settings
        builder.Property(u => u.Role)
            .HasConversion<string>()
            .HasMaxLength(16);
    }
}