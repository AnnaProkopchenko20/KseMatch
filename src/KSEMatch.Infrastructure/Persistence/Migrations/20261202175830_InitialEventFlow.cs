using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace KSEMatch.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialEventFlow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "ksematch");

            migrationBuilder.CreateTable(
                name: "DataProtectionKeys",
                schema: "ksematch",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FriendlyName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Xml = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataProtectionKeys", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Events",
                schema: "ksematch",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    Location = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    SourceUrl = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    ImagePath = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    StartsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    EndsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsPublished = table.Column<bool>(type: "boolean", nullable: false),
                    IsCancelled = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Events", x => x.Id);
                    table.CheckConstraint("event_time_order", "\"EndsAt\" >= \"StartsAt\"");
                    table.CheckConstraint("published_event_has_times", "NOT \"IsPublished\" OR (\"StartsAt\" IS NOT NULL AND \"EndsAt\" IS NOT NULL)");
                });

            migrationBuilder.CreateTable(
                name: "Users",
                schema: "ksematch",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GoogleSubject = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    GoogleIssuer = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    SlackMemberId = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    IsPublished = table.Column<bool>(type: "boolean", nullable: false),
                    IsDisabled = table.Column<bool>(type: "boolean", nullable: false),
                    SessionVersion = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    FirstLookingAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    PublicationAcceptedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Interests",
                schema: "ksematch",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    JoinedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Interests", x => new { x.UserId, x.EventId });
                    table.ForeignKey(
                        name: "FK_Interests_Events_EventId",
                        column: x => x.EventId,
                        principalSchema: "ksematch",
                        principalTable: "Events",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Interests_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "ksematch",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UsageEvents",
                schema: "ksematch",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: true),
                    Action = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UsageEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UsageEvents_Events_EventId",
                        column: x => x.EventId,
                        principalSchema: "ksematch",
                        principalTable: "Events",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UsageEvents_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "ksematch",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CheckIns",
                schema: "ksematch",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    Contacted = table.Column<bool>(type: "boolean", nullable: false),
                    FirstContactDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Agreed = table.Column<bool>(type: "boolean", nullable: true),
                    AttendedTogether = table.Column<bool>(type: "boolean", nullable: true),
                    Helped = table.Column<bool>(type: "boolean", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CheckIns", x => new { x.UserId, x.EventId });
                    table.ForeignKey(
                        name: "FK_CheckIns_Interests_UserId_EventId",
                        columns: x => new { x.UserId, x.EventId },
                        principalSchema: "ksematch",
                        principalTable: "Interests",
                        principalColumns: new[] { "UserId", "EventId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Events_IsPublished_StartsAt",
                schema: "ksematch",
                table: "Events",
                columns: new[] { "IsPublished", "StartsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Interests_EventId_IsActive",
                schema: "ksematch",
                table: "Interests",
                columns: new[] { "EventId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_UsageEvents_Action_OccurredAt",
                schema: "ksematch",
                table: "UsageEvents",
                columns: new[] { "Action", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_UsageEvents_EventId",
                schema: "ksematch",
                table: "UsageEvents",
                column: "EventId");

            migrationBuilder.CreateIndex(
                name: "IX_UsageEvents_UserId",
                schema: "ksematch",
                table: "UsageEvents",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_GoogleIssuer_GoogleSubject",
                schema: "ksematch",
                table: "Users",
                columns: new[] { "GoogleIssuer", "GoogleSubject" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CheckIns",
                schema: "ksematch");

            migrationBuilder.DropTable(
                name: "DataProtectionKeys",
                schema: "ksematch");

            migrationBuilder.DropTable(
                name: "UsageEvents",
                schema: "ksematch");

            migrationBuilder.DropTable(
                name: "Interests",
                schema: "ksematch");

            migrationBuilder.DropTable(
                name: "Events",
                schema: "ksematch");

            migrationBuilder.DropTable(
                name: "Users",
                schema: "ksematch");
        }
    }
}
