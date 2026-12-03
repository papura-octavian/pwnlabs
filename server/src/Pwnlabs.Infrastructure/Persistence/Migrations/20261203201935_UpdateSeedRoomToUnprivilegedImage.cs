using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pwnlabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UpdateSeedRoomToUnprivilegedImage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Rooms",
                keyColumn: "Id",
                keyValue: new Guid("01a1f000-0000-7000-8000-000000000001"),
                columns: new[] { "ContainerPort", "Image" },
                values: new object[] { 8080, "nginxinc/nginx-unprivileged:alpine" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Rooms",
                keyColumn: "Id",
                keyValue: new Guid("01a1f000-0000-7000-8000-000000000001"),
                columns: new[] { "ContainerPort", "Image" },
                values: new object[] { 80, "nginx:alpine" });
        }
    }
}
