using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pwnlabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSallyShopAdvancedRoom : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "Rooms",
                columns: new[] { "Id", "Category", "ContainerPort", "CreatedAt", "Description", "Difficulty", "Image", "IsPublished", "Points", "Slug", "Title" },
                values: new object[] { new Guid("01a1f000-0000-7000-8000-000000000003"), "Web", 8350, new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Utc), "A members-only shop. Chain a leaked .git repository, a cracked admin password and an admin-only diagnostic tool to turn your own account premium.", "Medium", "pwnlabs/sally-shop-advanced:latest", true, 40, "sally-shop-advanced", "Sally's Shop Advanced" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "Rooms",
                keyColumn: "Id",
                keyValue: new Guid("01a1f000-0000-7000-8000-000000000003"));
        }
    }
}
