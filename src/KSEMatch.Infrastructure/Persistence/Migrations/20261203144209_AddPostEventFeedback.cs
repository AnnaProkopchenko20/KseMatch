using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KSEMatch.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPostEventFeedback : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CheckIns_Interests_UserId_EventId",
                schema: "ksematch",
                table: "CheckIns");

            migrationBuilder.DropIndex(
                name: "IX_UsageEvents_UserId",
                schema: "ksematch",
                table: "UsageEvents");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "OutcomeConfirmedEndedAt",
                schema: "ksematch",
                table: "Events",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AttendanceOutcome",
                schema: "ksematch",
                table: "CheckIns",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ExperienceRating",
                schema: "ksematch",
                table: "CheckIns",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FeedbackRevision",
                schema: "ksematch",
                table: "CheckIns",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FeedbackSubmittedAt",
                schema: "ksematch",
                table: "CheckIns",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FeedbackUpdatedAt",
                schema: "ksematch",
                table: "CheckIns",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "HelpfulnessRating",
                schema: "ksematch",
                table: "CheckIns",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImprovementComment",
                schema: "ksematch",
                table: "CheckIns",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LastFeedbackRequestId",
                schema: "ksematch",
                table: "CheckIns",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "FeedbackPromptStates",
                schema: "ksematch",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    SnoozedUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DismissedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FeedbackPromptStates", x => new { x.UserId, x.EventId });
                    table.ForeignKey(
                        name: "FK_FeedbackPromptStates_Events_EventId",
                        column: x => x.EventId,
                        principalSchema: "ksematch",
                        principalTable: "Events",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FeedbackPromptStates_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "ksematch",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UsageEvents_UserId_EventId_Action",
                schema: "ksematch",
                table: "UsageEvents",
                columns: new[] { "UserId", "EventId", "Action" });

            migrationBuilder.CreateIndex(
                name: "IX_CheckIns_EventId",
                schema: "ksematch",
                table: "CheckIns",
                column: "EventId");

            migrationBuilder.AddCheckConstraint(
                name: "feedback_attendance_outcome",
                schema: "ksematch",
                table: "CheckIns",
                sql: "\"AttendanceOutcome\" BETWEEN 1 AND 4");

            migrationBuilder.AddCheckConstraint(
                name: "feedback_experience_rating",
                schema: "ksematch",
                table: "CheckIns",
                sql: "\"ExperienceRating\" BETWEEN 1 AND 5");

            migrationBuilder.AddCheckConstraint(
                name: "feedback_helpfulness_rating",
                schema: "ksematch",
                table: "CheckIns",
                sql: "\"HelpfulnessRating\" BETWEEN 1 AND 5");

            migrationBuilder.AddCheckConstraint(
                name: "feedback_revision",
                schema: "ksematch",
                table: "CheckIns",
                sql: "\"FeedbackRevision\" >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_FeedbackPromptStates_EventId",
                schema: "ksematch",
                table: "FeedbackPromptStates",
                column: "EventId");

            migrationBuilder.AddForeignKey(
                name: "FK_CheckIns_Events_EventId",
                schema: "ksematch",
                table: "CheckIns",
                column: "EventId",
                principalSchema: "ksematch",
                principalTable: "Events",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_CheckIns_Users_UserId",
                schema: "ksematch",
                table: "CheckIns",
                column: "UserId",
                principalSchema: "ksematch",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CheckIns_Events_EventId",
                schema: "ksematch",
                table: "CheckIns");

            migrationBuilder.DropForeignKey(
                name: "FK_CheckIns_Users_UserId",
                schema: "ksematch",
                table: "CheckIns");

            migrationBuilder.DropTable(
                name: "FeedbackPromptStates",
                schema: "ksematch");

            migrationBuilder.DropIndex(
                name: "IX_UsageEvents_UserId_EventId_Action",
                schema: "ksematch",
                table: "UsageEvents");

            migrationBuilder.DropIndex(
                name: "IX_CheckIns_EventId",
                schema: "ksematch",
                table: "CheckIns");

            migrationBuilder.DropCheckConstraint(
                name: "feedback_attendance_outcome",
                schema: "ksematch",
                table: "CheckIns");

            migrationBuilder.DropCheckConstraint(
                name: "feedback_experience_rating",
                schema: "ksematch",
                table: "CheckIns");

            migrationBuilder.DropCheckConstraint(
                name: "feedback_helpfulness_rating",
                schema: "ksematch",
                table: "CheckIns");

            migrationBuilder.DropCheckConstraint(
                name: "feedback_revision",
                schema: "ksematch",
                table: "CheckIns");

            migrationBuilder.DropColumn(
                name: "OutcomeConfirmedEndedAt",
                schema: "ksematch",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "AttendanceOutcome",
                schema: "ksematch",
                table: "CheckIns");

            migrationBuilder.DropColumn(
                name: "ExperienceRating",
                schema: "ksematch",
                table: "CheckIns");

            migrationBuilder.DropColumn(
                name: "FeedbackRevision",
                schema: "ksematch",
                table: "CheckIns");

            migrationBuilder.DropColumn(
                name: "FeedbackSubmittedAt",
                schema: "ksematch",
                table: "CheckIns");

            migrationBuilder.DropColumn(
                name: "FeedbackUpdatedAt",
                schema: "ksematch",
                table: "CheckIns");

            migrationBuilder.DropColumn(
                name: "HelpfulnessRating",
                schema: "ksematch",
                table: "CheckIns");

            migrationBuilder.DropColumn(
                name: "ImprovementComment",
                schema: "ksematch",
                table: "CheckIns");

            migrationBuilder.DropColumn(
                name: "LastFeedbackRequestId",
                schema: "ksematch",
                table: "CheckIns");

            migrationBuilder.CreateIndex(
                name: "IX_UsageEvents_UserId",
                schema: "ksematch",
                table: "UsageEvents",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_CheckIns_Interests_UserId_EventId",
                schema: "ksematch",
                table: "CheckIns",
                columns: new[] { "UserId", "EventId" },
                principalSchema: "ksematch",
                principalTable: "Interests",
                principalColumns: new[] { "UserId", "EventId" },
                onDelete: ReferentialAction.Cascade);
        }
    }
}
