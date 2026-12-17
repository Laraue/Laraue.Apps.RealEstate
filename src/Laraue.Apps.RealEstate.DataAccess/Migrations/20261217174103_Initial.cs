using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Laraue.Apps.RealEstate.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,");

            migrationBuilder.CreateTable(
                name: "cities",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cities", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "crawling_sessions",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    finished_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    advertisement_source = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_crawling_sessions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "images",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    url = table.Column<string>(type: "text", nullable: false),
                    last_available_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_images", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "interceptor_state",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    active_interceptor = table.Column<string>(type: "text", nullable: true),
                    interceptor_context = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_interceptor_state", x => x.user_id);
                });

            migrationBuilder.CreateTable(
                name: "job_states",
                columns: table => new
                {
                    job_name = table.Column<string>(type: "text", nullable: false),
                    job_data = table.Column<string>(type: "text", nullable: true),
                    last_execution_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    next_execution_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_job_states", x => x.job_name);
                });

            migrationBuilder.CreateTable(
                name: "transport_stops",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    city_id = table.Column<long>(type: "bigint", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    color = table.Column<string>(type: "text", nullable: false),
                    priority = table.Column<byte>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_transport_stops", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    telegram_id = table.Column<long>(type: "bigint", nullable: false),
                    telegram_user_name = table.Column<string>(type: "text", nullable: true),
                    telegram_language_code = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_users", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "streets",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    city_id = table.Column<long>(type: "bigint", nullable: false),
                    name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_streets", x => x.id);
                    table.ForeignKey(
                        name: "fk_streets_cities_city_id",
                        column: x => x.city_id,
                        principalTable: "cities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "selections",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "text", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    min_date = table.Column<string>(type: "text", nullable: true),
                    max_date = table.Column<string>(type: "text", nullable: true),
                    min_price = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    max_price = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    min_renovation_rating = table.Column<int>(type: "integer", nullable: true),
                    max_renovation_rating = table.Column<int>(type: "integer", nullable: true),
                    min_per_square_meter_price = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    max_per_square_meter_price = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    min_square = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    exclude_first_floor = table.Column<bool>(type: "boolean", nullable: false),
                    exclude_last_floor = table.Column<bool>(type: "boolean", nullable: false),
                    min_metro_station_priority = table.Column<byte>(type: "smallint", nullable: true),
                    sort_by = table.Column<int>(type: "integer", nullable: false),
                    sort_order_by = table.Column<int>(type: "integer", nullable: false),
                    metro_ids = table.Column<string>(type: "jsonb", nullable: true),
                    rooms_count = table.Column<string>(type: "jsonb", nullable: true),
                    notification_interval = table.Column<TimeSpan>(type: "interval", nullable: true),
                    sent_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    per_page = table.Column<int>(type: "integer", nullable: false)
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

            migrationBuilder.CreateTable(
                name: "houses",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    street_id = table.Column<long>(type: "bigint", nullable: false),
                    number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    number_normalized = table.Column<string[]>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_houses", x => x.id);
                    table.ForeignKey(
                        name: "fk_houses_streets_street_id",
                        column: x => x.street_id,
                        principalTable: "streets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "advertisements",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    source_id = table.Column<string>(type: "text", nullable: false),
                    link = table.Column<string>(type: "text", nullable: false),
                    source_type = table.Column<int>(type: "integer", nullable: false),
                    square = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    rooms_count = table.Column<int>(type: "integer", nullable: false),
                    floor_number = table.Column<int>(type: "integer", nullable: false),
                    total_floors_number = table.Column<int>(type: "integer", nullable: false),
                    short_description = table.Column<string>(type: "text", nullable: true),
                    total_price = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    listed_price = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    currency = table.Column<int>(type: "integer", nullable: false),
                    city_id = table.Column<long>(type: "bigint", nullable: false),
                    district = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    subdistrict = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    street = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    latitude = table.Column<double>(type: "double precision", nullable: true),
                    longitude = table.Column<double>(type: "double precision", nullable: true),
                    condition = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    building_status = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    published_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    square_meter_price = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    crawled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    first_time_crawled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    predicted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ready_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    renovation_rating = table.Column<int>(type: "integer", nullable: true),
                    advantages = table.Column<string[]>(type: "text[]", nullable: false),
                    problems = table.Column<string[]>(type: "text[]", nullable: false),
                    square_meter_predicted_price = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    ideality = table.Column<double>(type: "double precision", nullable: false),
                    flat_type = table.Column<int>(type: "integer", nullable: true),
                    house_id = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_advertisements", x => x.id);
                    table.ForeignKey(
                        name: "fk_advertisements_cities_city_id",
                        column: x => x.city_id,
                        principalTable: "cities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_advertisements_houses_house_id",
                        column: x => x.house_id,
                        principalTable: "houses",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "advertisement_images",
                columns: table => new
                {
                    advertisement_id = table.Column<long>(type: "bigint", nullable: false),
                    image_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_advertisement_images", x => new { x.advertisement_id, x.image_id });
                    table.ForeignKey(
                        name: "fk_advertisement_images_advertisements_advertisement_id",
                        column: x => x.advertisement_id,
                        principalTable: "advertisements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_advertisement_images_images_image_id",
                        column: x => x.image_id,
                        principalTable: "images",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "advertisement_transport_stops",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    advertisement_id = table.Column<long>(type: "bigint", nullable: false),
                    transport_stop_id = table.Column<long>(type: "bigint", nullable: false),
                    distance_in_minutes = table.Column<int>(type: "integer", nullable: false),
                    distance_type = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_advertisement_transport_stops", x => x.id);
                    table.ForeignKey(
                        name: "fk_advertisement_transport_stops_advertisements_advertisement_",
                        column: x => x.advertisement_id,
                        principalTable: "advertisements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_advertisement_transport_stops_transport_stops_transport_sto",
                        column: x => x.transport_stop_id,
                        principalTable: "transport_stops",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crawling_session_advertisements",
                columns: table => new
                {
                    crawling_session_id = table.Column<long>(type: "bigint", nullable: false),
                    advertisement_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_crawling_session_advertisements", x => new { x.advertisement_id, x.crawling_session_id });
                    table.ForeignKey(
                        name: "fk_crawling_session_advertisements_advertisements_advertisemen",
                        column: x => x.advertisement_id,
                        principalTable: "advertisements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_crawling_session_advertisements_crawling_sessions_crawling_",
                        column: x => x.crawling_session_id,
                        principalTable: "crawling_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "cities",
                columns: new[] { "id", "name" },
                values: new object[] { 1L, "Tbilisi" });

            migrationBuilder.CreateIndex(
                name: "ix_advertisement_images_image_id",
                table: "advertisement_images",
                column: "image_id");

            migrationBuilder.CreateIndex(
                name: "ix_advertisement_transport_stops_advertisement_id",
                table: "advertisement_transport_stops",
                column: "advertisement_id");

            migrationBuilder.CreateIndex(
                name: "ix_advertisement_transport_stops_transport_stop_id_advertiseme",
                table: "advertisement_transport_stops",
                columns: new[] { "transport_stop_id", "advertisement_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_advertisements_city_id",
                table: "advertisements",
                column: "city_id");

            migrationBuilder.CreateIndex(
                name: "ix_advertisements_floor_number",
                table: "advertisements",
                column: "floor_number");

            migrationBuilder.CreateIndex(
                name: "ix_advertisements_house_id",
                table: "advertisements",
                column: "house_id");

            migrationBuilder.CreateIndex(
                name: "ix_advertisements_predicted_at",
                table: "advertisements",
                column: "predicted_at");

            migrationBuilder.CreateIndex(
                name: "ix_advertisements_ready_at",
                table: "advertisements",
                column: "ready_at");

            migrationBuilder.CreateIndex(
                name: "ix_advertisements_renovation_rating",
                table: "advertisements",
                column: "renovation_rating");

            migrationBuilder.CreateIndex(
                name: "ix_advertisements_rooms_count",
                table: "advertisements",
                column: "rooms_count");

            migrationBuilder.CreateIndex(
                name: "ix_advertisements_short_description",
                table: "advertisements",
                column: "short_description")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_advertisements_source_type_source_id",
                table: "advertisements",
                columns: new[] { "source_type", "source_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_advertisements_square",
                table: "advertisements",
                column: "square");

            migrationBuilder.CreateIndex(
                name: "ix_advertisements_square_meter_price",
                table: "advertisements",
                column: "square_meter_price");

            migrationBuilder.CreateIndex(
                name: "ix_advertisements_total_price",
                table: "advertisements",
                column: "total_price");

            migrationBuilder.CreateIndex(
                name: "ix_advertisements_updated_at",
                table: "advertisements",
                column: "updated_at");

            migrationBuilder.CreateIndex(
                name: "ix_crawling_session_advertisements_crawling_session_id",
                table: "crawling_session_advertisements",
                column: "crawling_session_id");

            migrationBuilder.CreateIndex(
                name: "ix_houses_street_id_number",
                table: "houses",
                columns: new[] { "street_id", "number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_images_last_available_at",
                table: "images",
                column: "last_available_at");

            migrationBuilder.CreateIndex(
                name: "ix_images_url",
                table: "images",
                column: "url",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_selections_sent_at",
                table: "selections",
                column: "sent_at");

            migrationBuilder.CreateIndex(
                name: "ix_selections_user_id",
                table: "selections",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_streets_city_id_name",
                table: "streets",
                columns: new[] { "city_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_transport_stops_city_id_name",
                table: "transport_stops",
                columns: new[] { "city_id", "name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "advertisement_images");

            migrationBuilder.DropTable(
                name: "advertisement_transport_stops");

            migrationBuilder.DropTable(
                name: "crawling_session_advertisements");

            migrationBuilder.DropTable(
                name: "interceptor_state");

            migrationBuilder.DropTable(
                name: "job_states");

            migrationBuilder.DropTable(
                name: "selections");

            migrationBuilder.DropTable(
                name: "images");

            migrationBuilder.DropTable(
                name: "transport_stops");

            migrationBuilder.DropTable(
                name: "advertisements");

            migrationBuilder.DropTable(
                name: "crawling_sessions");

            migrationBuilder.DropTable(
                name: "users");

            migrationBuilder.DropTable(
                name: "houses");

            migrationBuilder.DropTable(
                name: "streets");

            migrationBuilder.DropTable(
                name: "cities");
        }
    }
}
