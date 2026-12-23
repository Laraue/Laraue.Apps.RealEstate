using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Laraue.Apps.RealEstate.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddDuplicateOf : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "duplicate_of_id",
                table: "advertisements",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_advertisements_duplicate_of_id",
                table: "advertisements",
                column: "duplicate_of_id");

            migrationBuilder.AddForeignKey(
                name: "fk_advertisements_advertisements_duplicate_of_id",
                table: "advertisements",
                column: "duplicate_of_id",
                principalTable: "advertisements",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_advertisements_advertisements_duplicate_of_id",
                table: "advertisements");

            migrationBuilder.DropIndex(
                name: "ix_advertisements_duplicate_of_id",
                table: "advertisements");

            migrationBuilder.DropColumn(
                name: "duplicate_of_id",
                table: "advertisements");
        }
    }
}
