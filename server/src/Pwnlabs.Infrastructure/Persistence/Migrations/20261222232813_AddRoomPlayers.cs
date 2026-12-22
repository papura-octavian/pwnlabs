using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pwnlabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRoomPlayers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_LabInstances_ContainerId",
                table: "LabInstances");

            migrationBuilder.AddColumn<int>(
                name: "Players",
                table: "Rooms",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.UpdateData(
                table: "Rooms",
                keyColumn: "Id",
                keyValue: new Guid("01a1f000-0000-7000-8000-000000000001"),
                column: "Players",
                value: 1);

            migrationBuilder.CreateIndex(
                name: "IX_LabInstances_ContainerId",
                table: "LabInstances",
                column: "ContainerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_LabInstances_ContainerId",
                table: "LabInstances");

            migrationBuilder.DropColumn(
                name: "Players",
                table: "Rooms");

            migrationBuilder.CreateIndex(
                name: "IX_LabInstances_ContainerId",
                table: "LabInstances",
                column: "ContainerId",
                unique: true);
        }
    }
}
