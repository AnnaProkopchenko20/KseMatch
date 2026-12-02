using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KSEMatch.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AllowIncompleteEventDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "published_event_has_times",
                schema: "ksematch",
                table: "Events");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "published_event_has_times",
                schema: "ksematch",
                table: "Events",
                sql: "NOT \"IsPublished\" OR (\"StartsAt\" IS NOT NULL AND \"EndsAt\" IS NOT NULL)");
        }
    }
}
