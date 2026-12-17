using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pwnlabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSallyShopRoom : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "Rooms",
                columns: new[] { "Id", "Category", "ContainerPort", "CreatedAt", "Description", "Difficulty", "Image", "IsPublished", "Points", "Slug", "Title" },
                values: new object[] { new Guid("01a1f000-0000-7000-8000-000000000002"), "Web", 8349, new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), "A small online shop with a staff login. The login form trusts what you type a little too much.", "Easy", "pwnlabs/sally-shop:latest", true, 20, "sally-shop", "Sally's Shop" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "Rooms",
                keyColumn: "Id",
                keyValue: new Guid("01a1f000-0000-7000-8000-000000000002"));
        }
    }
}
