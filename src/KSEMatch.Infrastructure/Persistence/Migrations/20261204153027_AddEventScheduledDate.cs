using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KSEMatch.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEventScheduledDate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "ScheduledDate",
                schema: "ksematch",
                table: "Events",
                type: "date",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE ksematch."Events" AS e
                SET "ScheduledDate" = d.day
                FROM (VALUES
                    ('6598ef4b-4af8-55c2-80c4-550c37dcc800'::uuid, DATE '2026-12-06'),
                    ('6444f1ea-1d17-5203-91e3-19e85c060739'::uuid, DATE '2026-12-18')
                ) AS d(id, day)
                WHERE e."Id" = d.id AND e."CreatorId" IS NULL
                  AND e."ScheduledDate" IS NULL AND e."StartsAt" IS NULL AND e."EndsAt" IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ScheduledDate",
                schema: "ksematch",
                table: "Events");
        }
    }
}
