using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pwnlabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddInstalledRooms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "Rooms",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "InstalledRooms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TeacherId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoomId = table.Column<Guid>(type: "uuid", nullable: false),
                    NextRoomId = table.Column<Guid>(type: "uuid", nullable: true),
                    InstalledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InstalledRooms", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InstalledRooms_Rooms_NextRoomId",
                        column: x => x.NextRoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_InstalledRooms_Rooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InstalledRooms_Users_TeacherId",
                        column: x => x.TeacherId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "Rooms",
                keyColumn: "Id",
                keyValue: new Guid("01a1f000-0000-7000-8000-000000000001"),
                column: "Version",
                value: 1);

            migrationBuilder.CreateIndex(
                name: "IX_InstalledRooms_NextRoomId",
                table: "InstalledRooms",
                column: "NextRoomId");

            migrationBuilder.CreateIndex(
                name: "IX_InstalledRooms_RoomId",
                table: "InstalledRooms",
                column: "RoomId");

            migrationBuilder.CreateIndex(
                name: "IX_InstalledRooms_TeacherId_RoomId",
                table: "InstalledRooms",
                columns: new[] { "TeacherId", "RoomId" },
                unique: true);

            // Until now every teacher saw every room of the server. They keep them; new teachers start with none.
            migrationBuilder.Sql("""
                INSERT INTO "InstalledRooms" ("Id", "TeacherId", "RoomId", "InstalledAt")
                SELECT gen_random_uuid(), u."Id", r."Id", now()
                FROM "Users" u CROSS JOIN "Rooms" r
                WHERE u."Role" = 'Teacher' AND r."OwnerId" IS NULL AND r."IsPublished"
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InstalledRooms");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Rooms");
        }
    }
}
