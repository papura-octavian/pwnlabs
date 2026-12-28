using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pwnlabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRoomMachineFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "NeedsRoot",
                table: "Rooms",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Ports",
                table: "Rooms",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'[]'::jsonb");

            migrationBuilder.UpdateData(
                table: "Rooms",
                keyColumn: "Id",
                keyValue: new Guid("01a1f000-0000-7000-8000-000000000001"),
                columns: new[] { "NeedsRoot", "Ports" },
                values: new object[] { false, "[]" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NeedsRoot",
                table: "Rooms");

            migrationBuilder.DropColumn(
                name: "Ports",
                table: "Rooms");
        }
    }
}
