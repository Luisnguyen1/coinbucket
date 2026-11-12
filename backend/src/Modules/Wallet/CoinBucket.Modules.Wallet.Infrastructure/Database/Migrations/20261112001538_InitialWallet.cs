using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoinBucket.Modules.Wallet.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class InitialWallet : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "wallet");

            migrationBuilder.CreateTable(
                name: "asset_networks",
                schema: "wallet",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    asset_code = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    network_code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    contract_address = table.Column<string>(
                        type: "character varying(128)",
                        maxLength: 128,
                        nullable: true
                    ),
                    deposit_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    withdraw_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_asset_networks", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "custody_movements",
                schema: "wallet",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    asset_code = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    kind = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    reference_id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_custody_movements", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "deposit_addresses",
                schema: "wallet",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    network_code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    address = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    memo = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_deposit_addresses", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "deposits",
                schema: "wallet",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    network_code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    asset_code = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    tx_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    output_index = table.Column<int>(type: "integer", nullable: false),
                    confirmations = table.Column<int>(type: "integer", nullable: false),
                    required_confirmations = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    detected_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    credited_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    credited_entry_id = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_deposits", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "networks",
                schema: "wallet",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    deposit_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    withdraw_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    confirmations_required = table.Column<int>(type: "integer", nullable: false),
                    block_explorer_url_template = table.Column<string>(
                        type: "character varying(512)",
                        maxLength: 512,
                        nullable: false
                    ),
                    withdraw_fee = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    min_withdraw_amount = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_networks", x => x.code);
                }
            );

            migrationBuilder.CreateTable(
                name: "reconciliation_checks",
                schema: "wallet",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    checked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    asset_code = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    custody_balance = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    ledger_balance = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    drift = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    healthy = table.Column<bool>(type: "boolean", nullable: false),
                    duration_ms = table.Column<int>(type: "integer", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reconciliation_checks", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "withdrawals",
                schema: "wallet",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    network_code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    asset_code = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    fee = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    address = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    memo = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    amount_usd = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    required_approvals = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    first_approved_by = table.Column<Guid>(type: "uuid", nullable: true),
                    first_approved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    second_approved_by = table.Column<Guid>(type: "uuid", nullable: true),
                    second_approved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    rejected_by = table.Column<Guid>(type: "uuid", nullable: true),
                    rejected_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    rejection_reason = table.Column<string>(
                        type: "character varying(512)",
                        maxLength: 512,
                        nullable: true
                    ),
                    tx_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    broadcast_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    confirmed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    settled_entry_id = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_withdrawals", x => x.id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "ix_asset_networks_asset_code_network_code",
                schema: "wallet",
                table: "asset_networks",
                columns: new[] { "asset_code", "network_code" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "ix_asset_networks_network_code",
                schema: "wallet",
                table: "asset_networks",
                column: "network_code"
            );

            migrationBuilder.CreateIndex(
                name: "ix_custody_movements_asset_code",
                schema: "wallet",
                table: "custody_movements",
                column: "asset_code"
            );

            migrationBuilder.CreateIndex(
                name: "ix_custody_movements_reference_id",
                schema: "wallet",
                table: "custody_movements",
                column: "reference_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_deposit_addresses_network_code_address",
                schema: "wallet",
                table: "deposit_addresses",
                columns: new[] { "network_code", "address" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "ix_deposit_addresses_user_id_network_code",
                schema: "wallet",
                table: "deposit_addresses",
                columns: new[] { "user_id", "network_code" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "ix_deposits_status_detected_at",
                schema: "wallet",
                table: "deposits",
                columns: new[] { "status", "detected_at" }
            );

            migrationBuilder.CreateIndex(
                name: "ix_deposits_tx_hash_output_index",
                schema: "wallet",
                table: "deposits",
                columns: new[] { "tx_hash", "output_index" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "ix_deposits_user_id_status",
                schema: "wallet",
                table: "deposits",
                columns: new[] { "user_id", "status" }
            );

            migrationBuilder.CreateIndex(
                name: "ix_reconciliation_checks_checked_at",
                schema: "wallet",
                table: "reconciliation_checks",
                column: "checked_at"
            );

            migrationBuilder.CreateIndex(
                name: "ix_withdrawals_status",
                schema: "wallet",
                table: "withdrawals",
                column: "status"
            );

            migrationBuilder.CreateIndex(
                name: "ix_withdrawals_user_id_created_at",
                schema: "wallet",
                table: "withdrawals",
                columns: new[] { "user_id", "created_at" }
            );

            // CUS-002 seed: the launch network registry. Fees/minimums are simulated launch values;
            // confirmations are per ADR-0007 (reorg window per chain, demo-friendly). Asset codes match
            // the Ledger module's seeded assets (BTC/ETH/USDT) — referenced by code only.
            migrationBuilder.InsertData(
                schema: "wallet",
                table: "networks",
                columns: new[]
                {
                    "code",
                    "name",
                    "deposit_enabled",
                    "withdraw_enabled",
                    "confirmations_required",
                    "block_explorer_url_template",
                    "withdraw_fee",
                    "min_withdraw_amount",
                    "is_active",
                },
                values: new object[,]
                {
                    { "BTC", "Bitcoin", true, true, 2, "https://mempool.space/tx/{txHash}", 0.00004m, 0.0001m, true },
                    {
                        "ETH",
                        "Ethereum (ERC-20)",
                        true,
                        true,
                        3,
                        "https://sepolia.etherscan.io/tx/{txHash}",
                        0.0008m,
                        0.001m,
                        true,
                    },
                    {
                        "BSC",
                        "BNB Smart Chain (BEP-20)",
                        true,
                        true,
                        3,
                        "https://bscscan.com/tx/{txHash}",
                        0.0002m,
                        0.001m,
                        true,
                    },
                    {
                        "TRON",
                        "Tron (TRC-20)",
                        true,
                        true,
                        1,
                        "https://tronscan.org/#/transaction/{txHash}",
                        1.0m,
                        10m,
                        true,
                    },
                }
            );

            // CUS-002 seed: the asset-network matrix. BTC on BTC, ETH native on ETH, USDT as ERC-20 on
            // ETH (contract address) and TRC-20 on TRON (contract address).
            migrationBuilder.InsertData(
                schema: "wallet",
                table: "asset_networks",
                columns: new[]
                {
                    "id",
                    "asset_code",
                    "network_code",
                    "contract_address",
                    "deposit_enabled",
                    "withdraw_enabled",
                    "created_at",
                },
                values: new object[,]
                {
                    {
                        "8be0e93e-0000-7000-8000-000000000001",
                        "BTC",
                        "BTC",
                        null,
                        true,
                        true,
                        new DateTimeOffset(2026, 11, 12, 0, 0, 0, TimeSpan.Zero),
                    },
                    {
                        "8be0e93e-0000-7000-8000-000000000002",
                        "ETH",
                        "ETH",
                        null,
                        true,
                        true,
                        new DateTimeOffset(2026, 11, 12, 0, 0, 0, TimeSpan.Zero),
                    },
                    {
                        "8be0e93e-0000-7000-8000-000000000003",
                        "USDT",
                        "ETH",
                        "0xdAC17F958D2ee523a2206206994597C13D831ec7",
                        true,
                        true,
                        new DateTimeOffset(2026, 11, 12, 0, 0, 0, TimeSpan.Zero),
                    },
                    {
                        "8be0e93e-0000-7000-8000-000000000004",
                        "USDT",
                        "TRON",
                        "TR7NHqjeKQxGTCi8q8ZY4pL8otSzgjLj6t",
                        true,
                        true,
                        new DateTimeOffset(2026, 11, 12, 0, 0, 0, TimeSpan.Zero),
                    },
                }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "asset_networks", schema: "wallet");

            migrationBuilder.DropTable(name: "custody_movements", schema: "wallet");

            migrationBuilder.DropTable(name: "deposit_addresses", schema: "wallet");

            migrationBuilder.DropTable(name: "deposits", schema: "wallet");

            migrationBuilder.DropTable(name: "networks", schema: "wallet");

            migrationBuilder.DropTable(name: "reconciliation_checks", schema: "wallet");

            migrationBuilder.DropTable(name: "withdrawals", schema: "wallet");
        }
    }
}
