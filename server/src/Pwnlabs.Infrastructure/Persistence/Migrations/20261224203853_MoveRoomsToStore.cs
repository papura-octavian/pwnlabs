using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pwnlabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MoveRoomsToStore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The rooms used to come from a folder of this repository. Now they come from the store, so the ones that
            // are here already become its first version. Teachers keep them, with all sessions and results.
            migrationBuilder.Sql("""
                UPDATE "Rooms" SET "StoreSlug" = "Slug"
                WHERE "OwnerId" IS NULL AND "StoreSlug" IS NULL AND "IsPublished"
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Images with these names were built from the folder, all others from the store.
            migrationBuilder.Sql("""
                UPDATE "Rooms" SET "StoreSlug" = NULL
                WHERE "OwnerId" IS NULL AND "Image" LIKE 'pwnlabs/%'
                """);
        }
    }
}
