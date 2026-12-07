using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoinBucket.Modules.Kyc.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddExpiryReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "expiry_reminders",
                schema: "kyc",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    verification_id = table.Column<Guid>(type: "uuid", nullable: false),
                    days_before = table.Column<int>(type: "integer", nullable: false),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_expiry_reminders", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_expiry_reminders_sent_at",
                schema: "kyc",
                table: "expiry_reminders",
                column: "sent_at");

            migrationBuilder.CreateIndex(
                name: "ix_expiry_reminders_verification_id_days_before",
                schema: "kyc",
                table: "expiry_reminders",
                columns: new[] { "verification_id", "days_before" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "expiry_reminders",
                schema: "kyc");
        }
    }
}
