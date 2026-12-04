using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KSEMatch.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddInterestEmails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "InterestNotificationEmail",
                schema: "ksematch",
                table: "Users",
                type: "character varying(254)",
                maxLength: 254,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EventInterestEmails",
                schema: "ksematch",
                columns: table => new
                {
                    RecipientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    AttemptedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EventInterestEmails", x => new { x.RecipientId, x.EventId });
                    table.ForeignKey(
                        name: "FK_EventInterestEmails_Events_EventId",
                        column: x => x.EventId,
                        principalSchema: "ksematch",
                        principalTable: "Events",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EventInterestEmails_Users_RecipientId",
                        column: x => x.RecipientId,
                        principalSchema: "ksematch",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EventInterestEmails_CreatedAt",
                schema: "ksematch",
                table: "EventInterestEmails",
                column: "CreatedAt",
                filter: "\"AttemptedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EventInterestEmails_EventId",
                schema: "ksematch",
                table: "EventInterestEmails",
                column: "EventId");

            migrationBuilder.Sql("""
                DO $grant$
                BEGIN
                    IF EXISTS (SELECT FROM pg_roles WHERE rolname = 'ksematch_app') THEN
                        GRANT SELECT, INSERT, UPDATE ("AttemptedAt") ON ksematch."EventInterestEmails" TO ksematch_app;
                    END IF;
                END $grant$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EventInterestEmails",
                schema: "ksematch");

            migrationBuilder.DropColumn(
                name: "InterestNotificationEmail",
                schema: "ksematch",
                table: "Users");
        }
    }
}
