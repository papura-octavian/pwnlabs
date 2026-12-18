using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pwnlabs.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Sally's Shop is no longer seeded with HasData: its row is now owned by rooms/sally-shop/room.json
    /// and kept up to date by RoomCatalogSync. EF scaffolded a DeleteData for that row; it was removed
    /// on purpose, so this migration only updates the model snapshot and leaves the data untouched.
    /// </summary>
    public partial class MoveRoomSeedToManifests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
