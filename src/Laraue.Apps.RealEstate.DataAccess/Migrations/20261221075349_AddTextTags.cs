using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Laraue.Apps.RealEstate.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddTextTags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "text_analyzed_at",
                table: "advertisements",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "text_model_version",
                table: "advertisements",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "text_tags",
                table: "advertisements",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateIndex(
                name: "ix_advertisements_text_analyzed_at",
                table: "advertisements",
                column: "text_analyzed_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_advertisements_text_analyzed_at",
                table: "advertisements");

            migrationBuilder.DropColumn(
                name: "text_analyzed_at",
                table: "advertisements");

            migrationBuilder.DropColumn(
                name: "text_model_version",
                table: "advertisements");

            migrationBuilder.DropColumn(
                name: "text_tags",
                table: "advertisements");
        }
    }
}
