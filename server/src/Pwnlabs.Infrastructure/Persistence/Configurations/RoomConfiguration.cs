using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Infrastructure.Persistence.Configurations;

public class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    public void Configure(EntityTypeBuilder<Room> builder)
    {
        // Primary Key
        builder.HasKey(r => r.Id);

        // Slug Configuration
        builder.Property(r => r.Slug)
            .IsRequired()
            .HasMaxLength(64);

        builder.HasIndex(r => r.Slug)
            .IsUnique();

        // Title Configuration
        builder.Property(r => r.Title)
            .IsRequired()
            .HasMaxLength(128);

        // Description Configuration
        builder.Property(r => r.Description)
            .IsRequired()
            .HasMaxLength(4000);

        // Image Configuration
        builder.Property(r => r.Image)
            .IsRequired()
            .HasMaxLength(256);

        // Category Configuration
        builder.Property(r => r.Category)
            .HasConversion<string>()
            .HasMaxLength(16);
        
        // Difficulty Configuration
        builder.Property(r => r.Difficulty)
            .HasConversion<string>()
            .HasMaxLength(16);

        // ==== Temporary Testing ====
        // Unpublished: it has no flag to find. It stays in the table because old labs point to it
        // (the relation is Restrict), but it no longer shows in the catalogue and cannot be started.
        builder.HasData(new Room
        {
            Id = Guid.Parse("01a1f000-0000-7000-8000-000000000001"),
            Slug = "nginx-welcome",
            Title = "Welcome to nginx",
            Description = "A test room that runs a plain nginx server.",
            Category = RoomCategory.Web,
            Difficulty = RoomDifficulty.Easy,
            Points = 10,
            Image = "nginxinc/nginx-unprivileged:alpine",
            ContainerPort = 8080,
            IsPublished = false,
            CreatedAt = new DateTime(2026, 11, 18, 0, 0, 0, DateTimeKind.Utc)
        });

        // ==== First vulnerable room: SQL injection at login ====
        // Image built from rooms/sally-shop (docker build -t pwnlabs/sally-shop:latest rooms/sally-shop).
        builder.HasData(new Room
        {
            Id = Guid.Parse("01a1f000-0000-7000-8000-000000000002"),
            Slug = "sally-shop",
            Title = "Sally's Shop",
            Description = "A small online shop with a staff login. The login form trusts what you type a little too much.",
            Category = RoomCategory.Web,
            Difficulty = RoomDifficulty.Easy,
            Points = 20,
            Image = "pwnlabs/sally-shop:latest",
            ContainerPort = 8349,
            IsPublished = true,
            CreatedAt = new DateTime(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc)
        });
    }
}