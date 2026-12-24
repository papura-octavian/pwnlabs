using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pwnlabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddChosenAiModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AiModel",
                table: "InstalledRooms",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AiModelPassed",
                table: "InstalledRooms",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AiTest",
                table: "InstalledRooms",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "AiTestLog",
                table: "InstalledRooms",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AiTestText",
                table: "InstalledRooms",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NextAiModel",
                table: "InstalledRooms",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AiModel",
                table: "InstalledRooms");

            migrationBuilder.DropColumn(
                name: "AiModelPassed",
                table: "InstalledRooms");

            migrationBuilder.DropColumn(
                name: "AiTest",
                table: "InstalledRooms");

            migrationBuilder.DropColumn(
                name: "AiTestLog",
                table: "InstalledRooms");

            migrationBuilder.DropColumn(
                name: "AiTestText",
                table: "InstalledRooms");

            migrationBuilder.DropColumn(
                name: "NextAiModel",
                table: "InstalledRooms");
        }
    }
}
