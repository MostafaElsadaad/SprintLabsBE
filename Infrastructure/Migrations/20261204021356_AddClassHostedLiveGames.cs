using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddClassHostedLiveGames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "ClassId",
                table: "LiveGames",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ScheduledAt",
                table: "LiveGames",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_LiveGames_ClassId_CreatedAt",
                table: "LiveGames",
                columns: new[] { "ClassId", "CreatedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_LiveGames_Classes_ClassId",
                table: "LiveGames",
                column: "ClassId",
                principalTable: "Classes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_LiveGames_Classes_ClassId",
                table: "LiveGames");

            migrationBuilder.DropIndex(
                name: "IX_LiveGames_ClassId_CreatedAt",
                table: "LiveGames");

            migrationBuilder.DropColumn(
                name: "ClassId",
                table: "LiveGames");

            migrationBuilder.DropColumn(
                name: "ScheduledAt",
                table: "LiveGames");
        }
    }
}
