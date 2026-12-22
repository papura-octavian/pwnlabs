using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pwnlabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Solves_UserId_RoomId",
                table: "Solves");

            migrationBuilder.DropIndex(
                name: "IX_FlagCaptures_UserId_RoomFlagId",
                table: "FlagCaptures");

            migrationBuilder.AddColumn<Guid>(
                name: "SessionId",
                table: "Solves",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SessionId",
                table: "LabInstances",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SessionId",
                table: "FlagCaptures",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Sessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    DurationMinutes = table.Column<int>(type: "integer", nullable: false),
                    IsExam = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    OpenedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    EndsAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PausedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ClosedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Sessions_Groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SessionEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    RoomId = table.Column<Guid>(type: "uuid", nullable: true),
                    Detail = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    At = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SessionEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SessionEvents_Rooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_SessionEvents_Sessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "Sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SessionEvents_Users_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SessionExtension",
                columns: table => new
                {
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Minutes = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SessionExtension", x => new { x.SessionId, x.StudentId });
                    table.ForeignKey(
                        name: "FK_SessionExtension_Sessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "Sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SessionExtension_Users_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SessionHint",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Text = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    SentAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SessionHint", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SessionHint_Sessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "Sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SessionRoom",
                columns: table => new
                {
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoomId = table.Column<Guid>(type: "uuid", nullable: false),
                    Order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SessionRoom", x => new { x.SessionId, x.RoomId });
                    table.ForeignKey(
                        name: "FK_SessionRoom_Rooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SessionRoom_Sessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "Sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Solves_SessionId",
                table: "Solves",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_Solves_UserId_RoomId_SessionId",
                table: "Solves",
                columns: new[] { "UserId", "RoomId", "SessionId" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "IX_LabInstances_SessionId",
                table: "LabInstances",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_FlagCaptures_SessionId",
                table: "FlagCaptures",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_FlagCaptures_UserId_RoomFlagId_SessionId",
                table: "FlagCaptures",
                columns: new[] { "UserId", "RoomFlagId", "SessionId" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "IX_SessionEvents_RoomId",
                table: "SessionEvents",
                column: "RoomId");

            migrationBuilder.CreateIndex(
                name: "IX_SessionEvents_SessionId_StudentId_At",
                table: "SessionEvents",
                columns: new[] { "SessionId", "StudentId", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_SessionEvents_StudentId",
                table: "SessionEvents",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_SessionExtension_StudentId",
                table: "SessionExtension",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_SessionHint_SessionId",
                table: "SessionHint",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_SessionRoom_RoomId",
                table: "SessionRoom",
                column: "RoomId");

            migrationBuilder.CreateIndex(
                name: "IX_Sessions_GroupId",
                table: "Sessions",
                column: "GroupId");

            migrationBuilder.AddForeignKey(
                name: "FK_FlagCaptures_Sessions_SessionId",
                table: "FlagCaptures",
                column: "SessionId",
                principalTable: "Sessions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_LabInstances_Sessions_SessionId",
                table: "LabInstances",
                column: "SessionId",
                principalTable: "Sessions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Solves_Sessions_SessionId",
                table: "Solves",
                column: "SessionId",
                principalTable: "Sessions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FlagCaptures_Sessions_SessionId",
                table: "FlagCaptures");

            migrationBuilder.DropForeignKey(
                name: "FK_LabInstances_Sessions_SessionId",
                table: "LabInstances");

            migrationBuilder.DropForeignKey(
                name: "FK_Solves_Sessions_SessionId",
                table: "Solves");

            migrationBuilder.DropTable(
                name: "SessionEvents");

            migrationBuilder.DropTable(
                name: "SessionExtension");

            migrationBuilder.DropTable(
                name: "SessionHint");

            migrationBuilder.DropTable(
                name: "SessionRoom");

            migrationBuilder.DropTable(
                name: "Sessions");

            migrationBuilder.DropIndex(
                name: "IX_Solves_SessionId",
                table: "Solves");

            migrationBuilder.DropIndex(
                name: "IX_Solves_UserId_RoomId_SessionId",
                table: "Solves");

            migrationBuilder.DropIndex(
                name: "IX_LabInstances_SessionId",
                table: "LabInstances");

            migrationBuilder.DropIndex(
                name: "IX_FlagCaptures_SessionId",
                table: "FlagCaptures");

            migrationBuilder.DropIndex(
                name: "IX_FlagCaptures_UserId_RoomFlagId_SessionId",
                table: "FlagCaptures");

            migrationBuilder.DropColumn(
                name: "SessionId",
                table: "Solves");

            migrationBuilder.DropColumn(
                name: "SessionId",
                table: "LabInstances");

            migrationBuilder.DropColumn(
                name: "SessionId",
                table: "FlagCaptures");

            migrationBuilder.CreateIndex(
                name: "IX_Solves_UserId_RoomId",
                table: "Solves",
                columns: new[] { "UserId", "RoomId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FlagCaptures_UserId_RoomFlagId",
                table: "FlagCaptures",
                columns: new[] { "UserId", "RoomFlagId" },
                unique: true);
        }
    }
}
