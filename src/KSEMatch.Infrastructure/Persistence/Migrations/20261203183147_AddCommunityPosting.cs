using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KSEMatch.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCommunityPosting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "TourVersion",
                schema: "ksematch",
                table: "Users",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CreatedAt",
                schema: "ksematch",
                table: "Events",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CreatorId",
                schema: "ksematch",
                table: "Events",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Revision",
                schema: "ksematch",
                table: "Events",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "UpdatedAt",
                schema: "ksematch",
                table: "Events",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EventPosters",
                schema: "ksematch",
                columns: table => new
                {
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    Content = table.Column<byte[]>(type: "bytea", nullable: false),
                    ContentType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Width = table.Column<int>(type: "integer", nullable: false),
                    Height = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EventPosters", x => x.EventId);
                    table.CheckConstraint("poster_storage_limit", "octet_length(\"Content\") <= 2097152 AND \"ContentType\" = 'image/webp'");
                    table.ForeignKey(
                        name: "FK_EventPosters_Events_EventId",
                        column: x => x.EventId,
                        principalSchema: "ksematch",
                        principalTable: "Events",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Events_CreatorId",
                schema: "ksematch",
                table: "Events",
                column: "CreatorId");

            migrationBuilder.AddForeignKey(
                name: "FK_Events_Users_CreatorId",
                schema: "ksematch",
                table: "Events",
                column: "CreatorId",
                principalSchema: "ksematch",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Runtime-role setup adds these policies after schema migration.
            // Remove them before dropping the columns they reference.
            migrationBuilder.Sql("""
                DROP POLICY IF EXISTS event_edit ON ksematch."Events";
                DROP POLICY IF EXISTS event_create ON ksematch."Events";
                DROP POLICY IF EXISTS event_read ON ksematch."Events";
                ALTER TABLE ksematch."Events" DISABLE ROW LEVEL SECURITY;
                """);
            migrationBuilder.DropForeignKey(
                name: "FK_Events_Users_CreatorId",
                schema: "ksematch",
                table: "Events");

            migrationBuilder.DropTable(
                name: "EventPosters",
                schema: "ksematch");

            migrationBuilder.DropIndex(
                name: "IX_Events_CreatorId",
                schema: "ksematch",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "TourVersion",
                schema: "ksematch",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                schema: "ksematch",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "CreatorId",
                schema: "ksematch",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "Revision",
                schema: "ksematch",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                schema: "ksematch",
                table: "Events");
        }
    }
}
