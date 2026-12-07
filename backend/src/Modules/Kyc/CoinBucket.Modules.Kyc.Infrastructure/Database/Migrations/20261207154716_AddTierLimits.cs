using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace CoinBucket.Modules.Kyc.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddTierLimits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "kyc_limits", schema: "kyc");

            migrationBuilder.CreateTable(
                name: "limit_consumptions",
                schema: "kyc",
                columns: table => new
                {
                    reference_id = table.Column<string>(
                        type: "character varying(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    operation = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    amount_usd = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                    consumed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    released_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_limit_consumptions", x => x.reference_id);
                }
            );

            migrationBuilder.CreateTable(
                name: "limit_usages",
                schema: "kyc",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    operation = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    period = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    period_start = table.Column<DateOnly>(type: "date", nullable: false),
                    used_amount_usd = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey(
                        "pk_limit_usages",
                        x => new
                        {
                            x.user_id,
                            x.operation,
                            x.period,
                            x.period_start,
                        }
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "tier_limits",
                schema: "kyc",
                columns: table => new
                {
                    tier = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    operation = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    period = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    max_amount_usd = table.Column<decimal>(
                        type: "numeric(38,18)",
                        precision: 38,
                        scale: 18,
                        nullable: true
                    ),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey(
                        "pk_tier_limits",
                        x => new
                        {
                            x.tier,
                            x.operation,
                            x.period,
                        }
                    );
                }
            );

            migrationBuilder.InsertData(
                schema: "kyc",
                table: "tier_limits",
                columns: new[] { "operation", "period", "tier", "max_amount_usd", "updated_at", "updated_by" },
                values: new object[,]
                {
                    {
                        "Deposit",
                        "Daily",
                        "Tier0",
                        0m,
                        new DateTimeOffset(
                            new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                            new TimeSpan(0, 0, 0, 0, 0)
                        ),
                        null,
                    },
                    {
                        "Deposit",
                        "Monthly",
                        "Tier0",
                        0m,
                        new DateTimeOffset(
                            new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                            new TimeSpan(0, 0, 0, 0, 0)
                        ),
                        null,
                    },
                    {
                        "Trade",
                        "Daily",
                        "Tier0",
                        0m,
                        new DateTimeOffset(
                            new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                            new TimeSpan(0, 0, 0, 0, 0)
                        ),
                        null,
                    },
                    {
                        "Trade",
                        "Monthly",
                        "Tier0",
                        0m,
                        new DateTimeOffset(
                            new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                            new TimeSpan(0, 0, 0, 0, 0)
                        ),
                        null,
                    },
                    {
                        "Withdrawal",
                        "Daily",
                        "Tier0",
                        0m,
                        new DateTimeOffset(
                            new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                            new TimeSpan(0, 0, 0, 0, 0)
                        ),
                        null,
                    },
                    {
                        "Withdrawal",
                        "Monthly",
                        "Tier0",
                        0m,
                        new DateTimeOffset(
                            new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                            new TimeSpan(0, 0, 0, 0, 0)
                        ),
                        null,
                    },
                    {
                        "Deposit",
                        "Daily",
                        "Tier1",
                        10000m,
                        new DateTimeOffset(
                            new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                            new TimeSpan(0, 0, 0, 0, 0)
                        ),
                        null,
                    },
                    {
                        "Deposit",
                        "Monthly",
                        "Tier1",
                        100000m,
                        new DateTimeOffset(
                            new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                            new TimeSpan(0, 0, 0, 0, 0)
                        ),
                        null,
                    },
                    {
                        "Trade",
                        "Daily",
                        "Tier1",
                        50000m,
                        new DateTimeOffset(
                            new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                            new TimeSpan(0, 0, 0, 0, 0)
                        ),
                        null,
                    },
                    {
                        "Trade",
                        "Monthly",
                        "Tier1",
                        500000m,
                        new DateTimeOffset(
                            new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                            new TimeSpan(0, 0, 0, 0, 0)
                        ),
                        null,
                    },
                    {
                        "Withdrawal",
                        "Daily",
                        "Tier1",
                        5000m,
                        new DateTimeOffset(
                            new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                            new TimeSpan(0, 0, 0, 0, 0)
                        ),
                        null,
                    },
                    {
                        "Withdrawal",
                        "Monthly",
                        "Tier1",
                        50000m,
                        new DateTimeOffset(
                            new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                            new TimeSpan(0, 0, 0, 0, 0)
                        ),
                        null,
                    },
                    {
                        "Deposit",
                        "Daily",
                        "Tier2",
                        200000m,
                        new DateTimeOffset(
                            new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                            new TimeSpan(0, 0, 0, 0, 0)
                        ),
                        null,
                    },
                    {
                        "Deposit",
                        "Monthly",
                        "Tier2",
                        2000000m,
                        new DateTimeOffset(
                            new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                            new TimeSpan(0, 0, 0, 0, 0)
                        ),
                        null,
                    },
                    {
                        "Trade",
                        "Daily",
                        "Tier2",
                        1000000m,
                        new DateTimeOffset(
                            new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                            new TimeSpan(0, 0, 0, 0, 0)
                        ),
                        null,
                    },
                    {
                        "Trade",
                        "Monthly",
                        "Tier2",
                        10000000m,
                        new DateTimeOffset(
                            new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                            new TimeSpan(0, 0, 0, 0, 0)
                        ),
                        null,
                    },
                    {
                        "Withdrawal",
                        "Daily",
                        "Tier2",
                        100000m,
                        new DateTimeOffset(
                            new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                            new TimeSpan(0, 0, 0, 0, 0)
                        ),
                        null,
                    },
                    {
                        "Withdrawal",
                        "Monthly",
                        "Tier2",
                        1000000m,
                        new DateTimeOffset(
                            new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                            new TimeSpan(0, 0, 0, 0, 0)
                        ),
                        null,
                    },
                }
            );

            migrationBuilder.CreateIndex(
                name: "ix_limit_consumptions_user_id",
                schema: "kyc",
                table: "limit_consumptions",
                column: "user_id"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "limit_consumptions", schema: "kyc");

            migrationBuilder.DropTable(name: "limit_usages", schema: "kyc");

            migrationBuilder.DropTable(name: "tier_limits", schema: "kyc");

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
        }
    }
}
