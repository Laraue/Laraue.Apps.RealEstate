using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Laraue.Apps.RealEstate.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class ReplaceSelectionsWithFlatSearches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "selections");

            migrationBuilder.DropIndex(
                name: "ix_flat_searches_notified_at",
                table: "flat_searches");

            migrationBuilder.DropColumn(
                name: "notifications_enabled",
                table: "flat_searches");

            migrationBuilder.AddColumn<DateTime>(
                name: "notifications_since",
                table: "flat_searches",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_flat_searches_notified_at",
                table: "flat_searches",
                column: "notified_at",
                filter: "notifications_since is not null");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_flat_searches_notified_at",
                table: "flat_searches");

            migrationBuilder.DropColumn(
                name: "notifications_since",
                table: "flat_searches");

            migrationBuilder.AddColumn<bool>(
                name: "notifications_enabled",
                table: "flat_searches",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "selections",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exclude_first_floor = table.Column<bool>(type: "boolean", nullable: false),
                    exclude_last_floor = table.Column<bool>(type: "boolean", nullable: false),
                    max_date = table.Column<string>(type: "text", nullable: true),
                    max_per_square_meter_price = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    max_price = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    max_renovation_rating = table.Column<int>(type: "integer", nullable: true),
                    metro_ids = table.Column<string>(type: "jsonb", nullable: true),
                    min_date = table.Column<string>(type: "text", nullable: true),
                    min_metro_station_priority = table.Column<byte>(type: "smallint", nullable: true),
                    min_per_square_meter_price = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    min_price = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    min_renovation_rating = table.Column<int>(type: "integer", nullable: true),
                    min_square = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    name = table.Column<string>(type: "text", nullable: false),
                    notification_interval = table.Column<TimeSpan>(type: "interval", nullable: true),
                    per_page = table.Column<int>(type: "integer", nullable: false),
                    rooms_count = table.Column<string>(type: "jsonb", nullable: true),
                    sent_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    sort_by = table.Column<int>(type: "integer", nullable: false),
                    sort_order_by = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_selections", x => x.id);
                    table.ForeignKey(
                        name: "fk_selections_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_flat_searches_notified_at",
                table: "flat_searches",
                column: "notified_at",
                filter: "notifications_enabled");

            migrationBuilder.CreateIndex(
                name: "ix_selections_sent_at",
                table: "selections",
                column: "sent_at");

            migrationBuilder.CreateIndex(
                name: "ix_selections_user_id",
                table: "selections",
                column: "user_id");
        }
    }
}
