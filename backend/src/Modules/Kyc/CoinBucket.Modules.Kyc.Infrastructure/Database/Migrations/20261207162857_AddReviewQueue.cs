using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoinBucket.Modules.Kyc.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddReviewQueue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "assigned_at",
                schema: "kyc",
                table: "verifications",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "assigned_reviewer_id",
                schema: "kyc",
                table: "verifications",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "review_notes",
                schema: "kyc",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    verification_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_id = table.Column<Guid>(type: "uuid", nullable: false),
                    note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_review_notes", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_review_notes_author_id",
                schema: "kyc",
                table: "review_notes",
                column: "author_id");

            migrationBuilder.CreateIndex(
                name: "ix_review_notes_verification_id_created_at",
                schema: "kyc",
                table: "review_notes",
                columns: new[] { "verification_id", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "review_notes",
                schema: "kyc");

            migrationBuilder.DropColumn(
                name: "assigned_at",
                schema: "kyc",
                table: "verifications");

            migrationBuilder.DropColumn(
                name: "assigned_reviewer_id",
                schema: "kyc",
                table: "verifications");
        }
    }
}
