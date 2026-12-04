using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KSEMatch.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEventCategory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Category",
                schema: "ksematch",
                table: "Events",
                type: "integer",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE ksematch."Events" AS e
                SET "Category" = source.category
                FROM (VALUES
                    ('1229e702-077f-5418-b6f8-d02e0bc83b33'::uuid, 1),
                    ('5ec78ef1-f772-5c22-8e37-26f2ebe105c1'::uuid, 2),
                    ('28a79249-ef1d-5d13-ab08-6804476de1f4'::uuid, 2),
                    ('f46c6e73-2739-5caa-b5dd-c0f3a2763382'::uuid, 2),
                    ('393fda48-3db7-51a9-8340-d8d32baf2a63'::uuid, 2),
                    ('b51ff70e-741c-5b54-a494-5e61d738da65'::uuid, 2),
                    ('f6069ff6-316d-5a9f-a0dc-b540846556e2'::uuid, 2),
                    ('6598ef4b-4af8-55c2-80c4-550c37dcc800'::uuid, 3),
                    ('f659d7d7-eda6-52f1-b972-f86c9fd0c5a4'::uuid, 3),
                    ('6444f1ea-1d17-5203-91e3-19e85c060739'::uuid, 4)
                ) AS source(id, category)
                WHERE e."Id" = source.id AND e."CreatorId" IS NULL AND e."Category" IS NULL;
                """);

            migrationBuilder.Sql("""
                DO $grant$
                BEGIN
                    IF EXISTS (SELECT FROM pg_roles WHERE rolname = 'ksematch_app') THEN
                        GRANT INSERT ("Category"), UPDATE ("Category") ON ksematch."Events" TO ksematch_app;
                    END IF;
                END $grant$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Category",
                schema: "ksematch",
                table: "Events");
        }
    }
}
