using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pwnlabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLabTimeExtensions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LifetimeEndsAt",
                table: "LabInstances",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<int>(
                name: "TimesExtended",
                table: "LabInstances",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Labs that run while pwnlabs is updated keep the end they had.
            migrationBuilder.Sql("""UPDATE "LabInstances" SET "LifetimeEndsAt" = "ExpiresAt";""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LifetimeEndsAt",
                table: "LabInstances");

            migrationBuilder.DropColumn(
                name: "TimesExtended",
                table: "LabInstances");
        }
    }
}
