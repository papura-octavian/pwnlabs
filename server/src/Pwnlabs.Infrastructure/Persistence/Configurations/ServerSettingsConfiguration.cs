using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Infrastructure.Persistence.Configurations;

public class ServerSettingsConfiguration : IEntityTypeConfiguration<ServerSettings>
{
    public void Configure(EntityTypeBuilder<ServerSettings> builder)
    {
        builder.ToTable("ServerSettings");
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.AiAddress).HasMaxLength(300);
        builder.Property(s => s.AiLockedKey).HasMaxLength(1000);
        builder.Property(s => s.AiFormat).HasConversion<string>().HasMaxLength(16).HasDefaultValue(AiFormat.Ollama);
    }
}
