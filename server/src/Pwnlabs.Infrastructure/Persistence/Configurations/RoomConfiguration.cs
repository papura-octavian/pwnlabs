using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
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

        builder.Property(r => r.Players).HasDefaultValue(1);
        builder.Property(r => r.Version).HasDefaultValue(1);
        // Stored as JSON, like Companions: a native integer[] seed drifts in EF's model check (the nginx-welcome
        // row), a JSON "[]" compares as equal.
        builder.Property(r => r.Ports)
            .HasColumnType("jsonb")
            .HasDefaultValueSql("'[]'::jsonb")
            .HasConversion(
                list => JsonSerializer.Serialize(list, JsonSerializerOptions.Default),
                json => JsonSerializer.Deserialize<List<int>>(json, JsonSerializerOptions.Default)!,
                new ValueComparer<List<int>>(
                    (a, b) => JsonSerializer.Serialize(a, JsonSerializerOptions.Default)
                        == JsonSerializer.Serialize(b, JsonSerializerOptions.Default),
                    list => JsonSerializer.Serialize(list, JsonSerializerOptions.Default).GetHashCode(),
                    list => list.ToList()));

        // Rooms of a teacher disappear with the account.
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.OwnerId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(r => r.StoreSlug).HasMaxLength(64);
        builder.Property(r => r.SolverImage).HasMaxLength(256);
        builder.Property(r => r.BuildStatus).HasConversion<string>().HasMaxLength(16).HasDefaultValue(RoomBuildStatus.Ready);
        builder.Property(r => r.Verification).HasConversion<string>().HasMaxLength(16).HasDefaultValue(RoomVerification.NotTested);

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

        // Starting account Configuration (optional, shown in the room brief)
        builder.Property(r => r.StartingUsername)
            .HasMaxLength(64);

        builder.Property(r => r.StartingPassword)
            .HasMaxLength(128);

        // Companion containers: always read and written together with the room, so a JSON column
        // is enough (no separate table).
        // The comparer tells EF how to notice that the list changed.
        builder.Property(r => r.Companions)
            .HasColumnType("jsonb")
            .HasDefaultValueSql("'[]'::jsonb")
            .HasConversion(
                list => JsonSerializer.Serialize(list, JsonSerializerOptions.Default),
                json => JsonSerializer.Deserialize<List<RoomCompanion>>(json, JsonSerializerOptions.Default)!,
                new ValueComparer<List<RoomCompanion>>(
                    (a, b) => JsonSerializer.Serialize(a, JsonSerializerOptions.Default)
                        == JsonSerializer.Serialize(b, JsonSerializerOptions.Default),
                    list => JsonSerializer.Serialize(list, JsonSerializerOptions.Default).GetHashCode(),
                    list => list.ToList()));

        // Category Configuration
        builder.Property(r => r.Category)
            .HasConversion<string>()
            .HasMaxLength(16);
        
        builder.Property(r => r.Topic).HasMaxLength(40);
        builder.Property(r => r.AiModel).HasMaxLength(100);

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

        // Real rooms are not seeded here. Teachers install them from the store or upload them.
    }
}