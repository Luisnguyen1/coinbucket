using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoinBucket.Modules.Trading.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class TradingApiProjectionTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "fee_tiers",
                schema: "trading",
                columns: table => new
                {
                    tier = table.Column<int>(type: "integer", nullable: false),
                    volume_threshold_usd = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    maker_bps = table.Column<int>(type: "integer", nullable: false),
                    taker_bps = table.Column<int>(type: "integer", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fee_tiers", x => x.tier);
                }
            );

            migrationBuilder.CreateTable(
                name: "orders",
                schema: "trading",
                columns: table => new
                {
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pair = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    client_order_id = table.Column<string>(
                        type: "character varying(36)",
                        maxLength: 36,
                        nullable: true
                    ),
                    side = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    time_in_force = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    stp_mode = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    price = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: true),
                    stop_price = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: true
                    ),
                    quantity = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    filled_quantity = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    filled_notional = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    locked_quote = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    locked_base = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    reject_reason = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    cancel_reason = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    triggered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_orders", x => x.order_id);
                }
            );

            migrationBuilder.CreateTable(
                name: "pairs",
                schema: "trading",
                columns: table => new
                {
                    symbol = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    base_asset = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    quote_asset = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    tick_size = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    step_size = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    min_notional = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    band_percent = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    base_precision = table.Column<int>(type: "integer", nullable: false),
                    quote_precision = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pairs", x => x.symbol);
                }
            );

            migrationBuilder.CreateTable(
                name: "trade_executions",
                schema: "trading",
                columns: table => new
                {
                    trade_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pair = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    price = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    maker_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    taker_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    maker_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    taker_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    aggressor_side = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    maker_fee = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    maker_fee_asset = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    taker_fee = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    taker_fee_asset = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    executed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    settled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_trade_executions", x => x.trade_id);
                }
            );

            migrationBuilder.CreateTable(
                name: "user_fee_tiers",
                schema: "trading",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tier = table.Column<int>(type: "integer", nullable: false),
                    volume30d_usd = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_fee_tiers", x => x.user_id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "ix_orders_pair_status",
                schema: "trading",
                table: "orders",
                columns: new[] { "pair", "status" }
            );

            migrationBuilder.CreateIndex(
                name: "ix_orders_user_id_client_order_id",
                schema: "trading",
                table: "orders",
                columns: new[] { "user_id", "client_order_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "ix_orders_user_id_pair_updated_at",
                schema: "trading",
                table: "orders",
                columns: new[] { "user_id", "pair", "updated_at" }
            );

            migrationBuilder.CreateIndex(
                name: "ix_orders_user_id_status",
                schema: "trading",
                table: "orders",
                columns: new[] { "user_id", "status" }
            );

            migrationBuilder.CreateIndex(
                name: "ix_trade_executions_maker_user_id_executed_at",
                schema: "trading",
                table: "trade_executions",
                columns: new[] { "maker_user_id", "executed_at" }
            );

            migrationBuilder.CreateIndex(
                name: "ix_trade_executions_pair_executed_at",
                schema: "trading",
                table: "trade_executions",
                columns: new[] { "pair", "executed_at" }
            );

            migrationBuilder.CreateIndex(
                name: "ix_trade_executions_settled_at",
                schema: "trading",
                table: "trade_executions",
                column: "settled_at",
                filter: "settled_at is null"
            );

            migrationBuilder.CreateIndex(
                name: "ix_trade_executions_taker_user_id_executed_at",
                schema: "trading",
                table: "trade_executions",
                columns: new[] { "taker_user_id", "executed_at" }
            );

            // TRD-001 seed pairs (base 8-dec, quote USDT 6-dec) and the TRD-008 default fee ladder.
            migrationBuilder.InsertData(
                schema: "trading",
                table: "pairs",
                columns: new[]
                {
                    "symbol",
                    "base_asset",
                    "quote_asset",
                    "tick_size",
                    "step_size",
                    "min_notional",
                    "band_percent",
                    "base_precision",
                    "quote_precision",
                    "status",
                    "created_at",
                    "updated_at",
                },
                values: new object[,]
                {
                    {
                        "BTCUSDT",
                        "BTC",
                        "USDT",
                        0.01m,
                        0.000001m,
                        10m,
                        10m,
                        8,
                        6,
                        "Trading",
                        new DateTimeOffset(2026, 11, 11, 0, 0, 0, TimeSpan.Zero),
                        new DateTimeOffset(2026, 11, 11, 0, 0, 0, TimeSpan.Zero),
                    },
                    {
                        "ETHUSDT",
                        "ETH",
                        "USDT",
                        0.01m,
                        0.000001m,
                        10m,
                        10m,
                        8,
                        6,
                        "Trading",
                        new DateTimeOffset(2026, 11, 11, 0, 0, 0, TimeSpan.Zero),
                        new DateTimeOffset(2026, 11, 11, 0, 0, 0, TimeSpan.Zero),
                    },
                    {
                        "BNBUSDT",
                        "BNB",
                        "USDT",
                        0.01m,
                        0.000001m,
                        10m,
                        10m,
                        8,
                        6,
                        "Trading",
                        new DateTimeOffset(2026, 11, 11, 0, 0, 0, TimeSpan.Zero),
                        new DateTimeOffset(2026, 11, 11, 0, 0, 0, TimeSpan.Zero),
                    },
                }
            );

            migrationBuilder.InsertData(
                schema: "trading",
                table: "fee_tiers",
                columns: new[] { "tier", "volume_threshold_usd", "maker_bps", "taker_bps" },
                values: new object[,]
                {
                    { 0, 0m, 10, 10 },
                    { 1, 10000m, 8, 9 },
                    { 2, 50000m, 7, 8 },
                    { 3, 100000m, 6, 7 },
                    { 4, 250000m, 5, 6 },
                    { 5, 500000m, 4, 5 },
                    { 6, 1000000m, 3, 4 },
                    { 7, 2500000m, 2, 3 },
                    { 8, 5000000m, 2, 2 },
                    { 9, 10000000m, 1, 2 },
                }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(schema: "trading", table: "fee_tiers", keyColumn: "tier", keyValue: 0);
            migrationBuilder.DeleteData(schema: "trading", table: "fee_tiers", keyColumn: "tier", keyValue: 1);
            migrationBuilder.DeleteData(schema: "trading", table: "fee_tiers", keyColumn: "tier", keyValue: 2);
            migrationBuilder.DeleteData(schema: "trading", table: "fee_tiers", keyColumn: "tier", keyValue: 3);
            migrationBuilder.DeleteData(schema: "trading", table: "fee_tiers", keyColumn: "tier", keyValue: 4);
            migrationBuilder.DeleteData(schema: "trading", table: "fee_tiers", keyColumn: "tier", keyValue: 5);
            migrationBuilder.DeleteData(schema: "trading", table: "fee_tiers", keyColumn: "tier", keyValue: 6);
            migrationBuilder.DeleteData(schema: "trading", table: "fee_tiers", keyColumn: "tier", keyValue: 7);
            migrationBuilder.DeleteData(schema: "trading", table: "fee_tiers", keyColumn: "tier", keyValue: 8);
            migrationBuilder.DeleteData(schema: "trading", table: "fee_tiers", keyColumn: "tier", keyValue: 9);
            migrationBuilder.DeleteData(schema: "trading", table: "pairs", keyColumn: "symbol", keyValue: "BTCUSDT");
            migrationBuilder.DeleteData(schema: "trading", table: "pairs", keyColumn: "symbol", keyValue: "ETHUSDT");
            migrationBuilder.DeleteData(schema: "trading", table: "pairs", keyColumn: "symbol", keyValue: "BNBUSDT");
            migrationBuilder.DropTable(name: "fee_tiers", schema: "trading");

            migrationBuilder.DropTable(name: "orders", schema: "trading");

            migrationBuilder.DropTable(name: "pairs", schema: "trading");

            migrationBuilder.DropTable(name: "trade_executions", schema: "trading");

            migrationBuilder.DropTable(name: "user_fee_tiers", schema: "trading");
        }
    }
}
