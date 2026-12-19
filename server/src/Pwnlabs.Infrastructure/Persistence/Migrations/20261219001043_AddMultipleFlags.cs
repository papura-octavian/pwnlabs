using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pwnlabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMultipleFlags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FlagHash",
                table: "LabInstances");

            migrationBuilder.CreateTable(
                name: "RoomFlags",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RoomId = table.Column<Guid>(type: "uuid", nullable: false),
                    Key = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Title = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Hint = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoomFlags", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RoomFlags_Rooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FlagCaptures",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoomFlagId = table.Column<Guid>(type: "uuid", nullable: false),
                    CapturedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FlagCaptures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FlagCaptures_RoomFlags_RoomFlagId",
                        column: x => x.RoomFlagId,
                        principalTable: "RoomFlags",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FlagCaptures_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LabFlags",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LabInstanceId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoomFlagId = table.Column<Guid>(type: "uuid", nullable: false),
                    FlagHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LabFlags", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LabFlags_LabInstances_LabInstanceId",
                        column: x => x.LabInstanceId,
                        principalTable: "LabInstances",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LabFlags_RoomFlags_RoomFlagId",
                        column: x => x.RoomFlagId,
                        principalTable: "RoomFlags",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FlagCaptures_RoomFlagId",
                table: "FlagCaptures",
                column: "RoomFlagId");

            migrationBuilder.CreateIndex(
                name: "IX_FlagCaptures_UserId_RoomFlagId",
                table: "FlagCaptures",
                columns: new[] { "UserId", "RoomFlagId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LabFlags_LabInstanceId_RoomFlagId",
                table: "LabFlags",
                columns: new[] { "LabInstanceId", "RoomFlagId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LabFlags_RoomFlagId",
                table: "LabFlags",
                column: "RoomFlagId");

            migrationBuilder.CreateIndex(
                name: "IX_RoomFlags_RoomId_Key",
                table: "RoomFlags",
                columns: new[] { "RoomId", "Key" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FlagCaptures");

            migrationBuilder.DropTable(
                name: "LabFlags");

            migrationBuilder.DropTable(
                name: "RoomFlags");

            migrationBuilder.AddColumn<string>(
                name: "FlagHash",
                table: "LabInstances",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");
        }
    }
}
