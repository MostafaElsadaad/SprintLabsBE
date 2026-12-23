using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MatchAnalyticsReceipts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AnalyticsReceivedAtUtc",
                table: "MatchHistoryOutboxMessages",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AnalyticsResultJson",
                table: "MatchHistoryOutboxMessages",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AnalyticsReceivedAtUtc",
                table: "MatchHistoryOutboxMessages");

            migrationBuilder.DropColumn(
                name: "AnalyticsResultJson",
                table: "MatchHistoryOutboxMessages");
        }
    }
}
