using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoinBucket.Modules.Market.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class InitialMarket : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS timescaledb;");

            migrationBuilder.EnsureSchema(name: "market");

            migrationBuilder.CreateTable(
                name: "coins",
                schema: "market",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    external_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    slug = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    symbol = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    image_url = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    rank = table.Column<int>(type: "integer", nullable: true),
                    price_usd = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    change24h_pct = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: true
                    ),
                    market_cap_usd = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: true
                    ),
                    volume24h_usd = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: true
                    ),
                    circulating_supply = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: true
                    ),
                    total_supply = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: true
                    ),
                    max_supply = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: true
                    ),
                    high24h_usd = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: true
                    ),
                    low24h_usd = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: true
                    ),
                    ath_usd = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: true),
                    ath_date = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_coins", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "price_ticks",
                schema: "market",
                columns: table => new
                {
                    coin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    time = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    price_usd = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    volume24h_usd = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_price_ticks", x => new { x.coin_id, x.time });
                    table.ForeignKey(
                        name: "fk_price_ticks_coins_coin_id",
                        column: x => x.coin_id,
                        principalSchema: "market",
                        principalTable: "coins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "watchlist_items",
                schema: "market",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    coin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    added_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_watchlist_items", x => new { x.user_id, x.coin_id });
                    table.ForeignKey(
                        name: "fk_watchlist_items_coins_coin_id",
                        column: x => x.coin_id,
                        principalSchema: "market",
                        principalTable: "coins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "ix_coins_external_id",
                schema: "market",
                table: "coins",
                column: "external_id",
                unique: true
            );

            migrationBuilder.CreateIndex(name: "ix_coins_rank", schema: "market", table: "coins", column: "rank");

            migrationBuilder.CreateIndex(
                name: "ix_coins_slug",
                schema: "market",
                table: "coins",
                column: "slug",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "ix_watchlist_items_coin_id",
                schema: "market",
                table: "watchlist_items",
                column: "coin_id"
            );

            // TimescaleDB: partition price ticks by time (7-day chunks), compress chunks older than 7 days.
            migrationBuilder.Sql(
                "SELECT create_hypertable('market.price_ticks', by_range('time', INTERVAL '7 days'), if_not_exists => TRUE);"
            );
            migrationBuilder.Sql(
                "ALTER TABLE market.price_ticks SET (timescaledb.compress, timescaledb.compress_segmentby = 'coin_id', timescaledb.compress_orderby = 'time DESC');"
            );
            migrationBuilder.Sql(
                "SELECT add_compression_policy('market.price_ticks', INTERVAL '7 days', if_not_exists => TRUE);"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "price_ticks", schema: "market");

            migrationBuilder.DropTable(name: "watchlist_items", schema: "market");

            migrationBuilder.DropTable(name: "coins", schema: "market");
        }
    }
}
