using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pwnlabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAiKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AiAnswersEach",
                table: "Sessions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AiAddress",
                table: "ServerSettings",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AiFormat",
                table: "ServerSettings",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Ollama");

            migrationBuilder.AddColumn<string>(
                name: "AiLockedKey",
                table: "ServerSettings",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AiWithKey",
                table: "InstalledRooms",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "NextAiWithKey",
                table: "InstalledRooms",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "AiUses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TeacherId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: true),
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    Answers = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiUses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AiUses_Sessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "Sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AiUses_Users_TeacherId",
                        column: x => x.TeacherId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AiUses_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TeacherAiKeys",
                columns: table => new
                {
                    TeacherId = table.Column<Guid>(type: "uuid", nullable: false),
                    Address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    LockedKey = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    KeyEnding = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    Model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    AnswersEach = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeacherAiKeys", x => x.TeacherId);
                    table.ForeignKey(
                        name: "FK_TeacherAiKeys_Users_TeacherId",
                        column: x => x.TeacherId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AiUses_SessionId_UserId",
                table: "AiUses",
                columns: new[] { "SessionId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_AiUses_TeacherId_UserId_SessionId_Day",
                table: "AiUses",
                columns: new[] { "TeacherId", "UserId", "SessionId", "Day" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "IX_AiUses_UserId",
                table: "AiUses",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AiUses");

            migrationBuilder.DropTable(
                name: "TeacherAiKeys");

            migrationBuilder.DropColumn(
                name: "AiAnswersEach",
                table: "Sessions");

            migrationBuilder.DropColumn(
                name: "AiAddress",
                table: "ServerSettings");

            migrationBuilder.DropColumn(
                name: "AiFormat",
                table: "ServerSettings");

            migrationBuilder.DropColumn(
                name: "AiLockedKey",
                table: "ServerSettings");

            migrationBuilder.DropColumn(
                name: "AiWithKey",
                table: "InstalledRooms");

            migrationBuilder.DropColumn(
                name: "NextAiWithKey",
                table: "InstalledRooms");
        }
    }
}
