using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoinBucket.Modules.Kyc.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class InitialKyc : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "kyc");

            migrationBuilder.CreateTable(
                name: "kyc_limits",
                schema: "kyc",
                columns: table => new
                {
                    tier = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    action = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    period = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    limit_usd = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey(
                        "pk_kyc_limits",
                        x => new
                        {
                            x.tier,
                            x.action,
                            x.period,
                        }
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "kyc_profiles",
                schema: "kyc",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tier = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    provider_reference = table.Column<string>(
                        type: "character varying(128)",
                        maxLength: 128,
                        nullable: true
                    ),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    decided_by = table.Column<Guid>(type: "uuid", nullable: true),
                    rejection_reason = table.Column<string>(
                        type: "character varying(1024)",
                        maxLength: 1024,
                        nullable: true
                    ),
                    recheck_due_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_kyc_profiles", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "kyc_reviews",
                schema: "kyc",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tier = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    provider_note = table.Column<string>(
                        type: "character varying(1024)",
                        maxLength: 1024,
                        nullable: true
                    ),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    decided_by = table.Column<Guid>(type: "uuid", nullable: true),
                    decision_note = table.Column<string>(
                        type: "character varying(1024)",
                        maxLength: 1024,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_kyc_reviews", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "kyc_webhook_events",
                schema: "kyc",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    provider_reference = table.Column<string>(
                        type: "character varying(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    payload_json = table.Column<string>(type: "jsonb", nullable: true),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_kyc_webhook_events", x => x.id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "ix_kyc_profiles_provider_reference",
                schema: "kyc",
                table: "kyc_profiles",
                column: "provider_reference",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "ix_kyc_profiles_recheck_due_at",
                schema: "kyc",
                table: "kyc_profiles",
                column: "recheck_due_at"
            );

            migrationBuilder.CreateIndex(
                name: "ix_kyc_profiles_user_id",
                schema: "kyc",
                table: "kyc_profiles",
                column: "user_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "ix_kyc_reviews_status",
                schema: "kyc",
                table: "kyc_reviews",
                column: "status"
            );

            migrationBuilder.CreateIndex(
                name: "ix_kyc_reviews_user_id",
                schema: "kyc",
                table: "kyc_reviews",
                column: "user_id"
            );

            // KYC-003: default caps (USD-equivalent) so limits work before an admin ever edits them.
            // Tier 0 cannot withdraw at all; values are editable at runtime via PUT /api/kyc/admin/limits.
            // Enum keys are stored as their string names ("Tier1", "Trade", "Daily", ...).
            migrationBuilder.InsertData(
                schema: "kyc",
                table: "kyc_limits",
                columns: new[] { "tier", "action", "period", "limit_usd" },
                values: new object[,]
                {
                    { "Tier0", "Trade", "Daily", 1_000m },
                    { "Tier0", "Trade", "Monthly", 10_000m },
                    { "Tier0", "Deposit", "Daily", 1_000m },
                    { "Tier0", "Deposit", "Monthly", 5_000m },
                    { "Tier0", "Withdraw", "Daily", 0m },
                    { "Tier0", "Withdraw", "Monthly", 0m },
                    { "Tier1", "Trade", "Daily", 50_000m },
                    { "Tier1", "Trade", "Monthly", 200_000m },
                    { "Tier1", "Deposit", "Daily", 50_000m },
                    { "Tier1", "Deposit", "Monthly", 200_000m },
                    { "Tier1", "Withdraw", "Daily", 10_000m },
                    { "Tier1", "Withdraw", "Monthly", 50_000m },
                    { "Tier2", "Trade", "Daily", 1_000_000m },
                    { "Tier2", "Trade", "Monthly", 5_000_000m },
                    { "Tier2", "Deposit", "Daily", 1_000_000m },
                    { "Tier2", "Deposit", "Monthly", 5_000_000m },
                    { "Tier2", "Withdraw", "Daily", 500_000m },
                    { "Tier2", "Withdraw", "Monthly", 2_000_000m },
                }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "kyc_limits", schema: "kyc");

            migrationBuilder.DropTable(name: "kyc_profiles", schema: "kyc");

            migrationBuilder.DropTable(name: "kyc_reviews", schema: "kyc");

            migrationBuilder.DropTable(name: "kyc_webhook_events", schema: "kyc");
        }
    }
}
