using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KSEMatch.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSlackAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SlackTeamId",
                schema: "ksematch",
                table: "Users",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerifiedSlackMemberId",
                schema: "ksematch",
                table: "Users",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_SlackTeamId_VerifiedSlackMemberId",
                schema: "ksematch",
                table: "Users",
                columns: new[] { "SlackTeamId", "VerifiedSlackMemberId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_SlackTeamId_VerifiedSlackMemberId",
                schema: "ksematch",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "SlackTeamId",
                schema: "ksematch",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "VerifiedSlackMemberId",
                schema: "ksematch",
                table: "Users");
        }
    }
}
