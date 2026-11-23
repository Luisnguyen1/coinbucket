using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoinBucket.Modules.Market.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddPriceAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "price_alerts",
                schema: "market",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    coin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    threshold_value = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    threshold_pct = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: true
                    ),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    triggered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    trigger_price = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: true
                    ),
                    canceled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_price_alerts", x => x.id);
                    table.ForeignKey(
                        name: "fk_price_alerts_coins_coin_id",
                        column: x => x.coin_id,
                        principalSchema: "market",
                        principalTable: "coins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "ix_price_alerts_coin_id",
                schema: "market",
                table: "price_alerts",
                column: "coin_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_price_alerts_status_coin_id",
                schema: "market",
                table: "price_alerts",
                columns: new[] { "status", "coin_id" }
            );

            migrationBuilder.CreateIndex(
                name: "ix_price_alerts_user_id",
                schema: "market",
                table: "price_alerts",
                column: "user_id"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "price_alerts", schema: "market");
        }
    }
}
