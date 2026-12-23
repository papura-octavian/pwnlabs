using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Infrastructure.Persistence.Configurations;

public class StarredRoomConfiguration : IEntityTypeConfiguration<StarredRoom>
{
    public void Configure(EntityTypeBuilder<StarredRoom> builder)
    {
        // The pair is the key: a room has at most one star from each teacher.
        builder.HasKey(s => new { s.UserId, s.RoomId });

        builder.HasOne(s => s.User).WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(s => s.Room).WithMany().HasForeignKey(s => s.RoomId).OnDelete(DeleteBehavior.Cascade);
    }
}
