using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Laraue.Apps.RealEstate.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddValueScore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "value_area",
                table: "advertisements",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "value_percentile",
                table: "advertisements",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "value_pool_size",
                table: "advertisements",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "value_score",
                table: "advertisements",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_advertisements_value_score",
                table: "advertisements",
                column: "value_score");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_advertisements_value_score",
                table: "advertisements");

            migrationBuilder.DropColumn(
                name: "value_area",
                table: "advertisements");

            migrationBuilder.DropColumn(
                name: "value_percentile",
                table: "advertisements");

            migrationBuilder.DropColumn(
                name: "value_pool_size",
                table: "advertisements");

            migrationBuilder.DropColumn(
                name: "value_score",
                table: "advertisements");
        }
    }
}
