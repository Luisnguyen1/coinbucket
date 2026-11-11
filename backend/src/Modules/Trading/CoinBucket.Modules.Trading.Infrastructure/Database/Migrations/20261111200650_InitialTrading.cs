using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoinBucket.Modules.Trading.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class InitialTrading : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "trading");

            migrationBuilder.CreateTable(
                name: "command_log",
                schema: "trading",
                columns: table => new
                {
                    pair = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    sequence = table.Column<long>(type: "bigint", nullable: false),
                    command_json = table.Column<string>(type: "jsonb", nullable: false),
                    appended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_command_log", x => new { x.pair, x.sequence });
                }
            );

            migrationBuilder.CreateTable(
                name: "engine_snapshots",
                schema: "trading",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    pair = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    last_sequence = table.Column<long>(type: "bigint", nullable: false),
                    state_json = table.Column<string>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_engine_snapshots", x => x.id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "ix_command_log_pair_sequence",
                schema: "trading",
                table: "command_log",
                columns: new[] { "pair", "sequence" }
            );

            migrationBuilder.CreateIndex(
                name: "ix_engine_snapshots_pair_last_sequence",
                schema: "trading",
                table: "engine_snapshots",
                columns: new[] { "pair", "last_sequence" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "command_log", schema: "trading");

            migrationBuilder.DropTable(name: "engine_snapshots", schema: "trading");
        }
    }
}
