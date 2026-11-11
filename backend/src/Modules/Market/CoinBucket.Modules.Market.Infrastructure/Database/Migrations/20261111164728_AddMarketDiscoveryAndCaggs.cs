using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoinBucket.Modules.Market.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddMarketDiscoveryAndCaggs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "categories_synced_at",
                schema: "market",
                table: "coins",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "coin_categories",
                schema: "market",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    external_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_coin_categories", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "coin_view_counts",
                schema: "market",
                columns: table => new
                {
                    coin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    hour = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    view_count = table.Column<int>(type: "integer", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_coin_view_counts", x => new { x.coin_id, x.hour });
                    table.ForeignKey(
                        name: "fk_coin_view_counts_coins_coin_id",
                        column: x => x.coin_id,
                        principalSchema: "market",
                        principalTable: "coins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "fx_rates",
                schema: "market",
                columns: table => new
                {
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    rate_per_usd = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fx_rates", x => x.currency);
                }
            );

            migrationBuilder.CreateTable(
                name: "coin_category_links",
                schema: "market",
                columns: table => new
                {
                    coin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category_id = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_coin_category_links", x => new { x.coin_id, x.category_id });
                    table.ForeignKey(
                        name: "fk_coin_category_links_coin_categories_category_id",
                        column: x => x.category_id,
                        principalSchema: "market",
                        principalTable: "coin_categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "fk_coin_category_links_coins_coin_id",
                        column: x => x.coin_id,
                        principalSchema: "market",
                        principalTable: "coins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "ix_coin_categories_external_id",
                schema: "market",
                table: "coin_categories",
                column: "external_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "ix_coin_category_links_category_id",
                schema: "market",
                table: "coin_category_links",
                column: "category_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_coin_view_counts_hour",
                schema: "market",
                table: "coin_view_counts",
                column: "hour"
            );

            // MKT-006: continuous aggregates for 1h/1d candles, served by the candle endpoint for those
            // intervals. Real-time aggregation (the default) unions not-yet-materialized recent buckets
            // from the raw hypertable, so freshly inserted ticks are visible immediately.
            migrationBuilder.Sql(
                """
                CREATE MATERIALIZED VIEW IF NOT EXISTS market.candles_1h
                WITH (timescaledb.continuous, timescaledb.materialized_only = false) AS
                SELECT coin_id,
                       time_bucket(INTERVAL '1 hour', time) AS bucket,
                       first(price_usd, time)  AS open_price,
                       max(price_usd)          AS high_price,
                       min(price_usd)          AS low_price,
                       last(price_usd, time)   AS close_price,
                       max(volume24h_usd)      AS volume24h
                FROM market.price_ticks
                GROUP BY coin_id, bucket
                WITH NO DATA;
                """
            );
            migrationBuilder.Sql(
                """
                CREATE MATERIALIZED VIEW IF NOT EXISTS market.candles_1d
                WITH (timescaledb.continuous, timescaledb.materialized_only = false) AS
                SELECT coin_id,
                       time_bucket(INTERVAL '1 day', time) AS bucket,
                       first(price_usd, time)  AS open_price,
                       max(price_usd)          AS high_price,
                       min(price_usd)          AS low_price,
                       last(price_usd, time)   AS close_price,
                       max(volume24h_usd)      AS volume24h
                FROM market.price_ticks
                GROUP BY coin_id, bucket
                WITH NO DATA;
                """
            );
            migrationBuilder.Sql(
                "CREATE INDEX IF NOT EXISTS ix_candles_1h_coin_bucket ON market.candles_1h (coin_id, bucket DESC);"
            );
            migrationBuilder.Sql(
                "CREATE INDEX IF NOT EXISTS ix_candles_1d_coin_bucket ON market.candles_1d (coin_id, bucket DESC);"
            );
            migrationBuilder.Sql(
                """
                SELECT add_continuous_aggregate_policy('market.candles_1h',
                    start_offset => INTERVAL '3 days', end_offset => INTERVAL '1 hour',
                    schedule_interval => INTERVAL '30 minutes', if_not_exists => TRUE);
                """
            );
            migrationBuilder.Sql(
                """
                SELECT add_continuous_aggregate_policy('market.candles_1d',
                    start_offset => INTERVAL '30 days', end_offset => INTERVAL '1 day',
                    schedule_interval => INTERVAL '1 hour', if_not_exists => TRUE);
                """
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "coin_category_links", schema: "market");

            migrationBuilder.DropTable(name: "coin_view_counts", schema: "market");

            migrationBuilder.DropTable(name: "fx_rates", schema: "market");

            migrationBuilder.DropTable(name: "coin_categories", schema: "market");

            migrationBuilder.DropColumn(name: "categories_synced_at", schema: "market", table: "coins");

            migrationBuilder.Sql("SELECT remove_continuous_aggregate_policy('market.candles_1h', if_exists => TRUE);");
            migrationBuilder.Sql("SELECT remove_continuous_aggregate_policy('market.candles_1d', if_exists => TRUE);");
            migrationBuilder.Sql("DROP MATERIALIZED VIEW IF EXISTS market.candles_1h;");
            migrationBuilder.Sql("DROP MATERIALIZED VIEW IF EXISTS market.candles_1d;");
        }
    }
}
