using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KSEMatch.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAnalyticsDeletionRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AnalyticsDeletionRequests",
                schema: "ksematch",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnalyticsDeletionRequests", x => x.UserId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsDeletionRequests_RequestedAt",
                schema: "ksematch",
                table: "AnalyticsDeletionRequests",
                column: "RequestedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AnalyticsDeletionRequests",
                schema: "ksematch");
        }
    }
}
