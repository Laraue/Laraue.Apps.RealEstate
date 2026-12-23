using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Laraue.Apps.RealEstate.DataAccess.Migrations
{
    /// <summary>
    /// Sets the tag <c>DeveloperListing</c> (1024) by the rule of <c>DeveloperListing.Matches</c> on the ss.ge flats
    /// that have tags already, so the worker does not have to read all descriptions again. It sets the tag on the others itself.
    /// </summary>
    public partial class FlagDeveloperListings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                UPDATE advertisements
                SET text_tags = text_tags | 1024
                WHERE text_analyzed_at IS NOT NULL
                    AND source_type = 0
                    AND floor_number = 0
                    AND condition IS NULL
                    AND building_status IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE advertisements SET text_tags = text_tags & ~1024::bigint WHERE text_tags & 1024 <> 0;");
        }
    }
}
