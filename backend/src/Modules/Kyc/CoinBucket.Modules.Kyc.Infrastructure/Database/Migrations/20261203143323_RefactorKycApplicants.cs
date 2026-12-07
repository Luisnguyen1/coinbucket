using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoinBucket.Modules.Kyc.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class RefactorKycApplicants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "kyc_profiles", schema: "kyc");

            migrationBuilder.AddColumn<Guid>(
                name: "verification_id",
                schema: "kyc",
                table: "kyc_reviews",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000")
            );

            migrationBuilder.CreateTable(
                name: "applicants",
                schema: "kyc",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    current_tier = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    email_verified = table.Column<bool>(type: "boolean", nullable: false),
                    provider_applicant_id = table.Column<string>(
                        type: "character varying(128)",
                        maxLength: 128,
                        nullable: true
                    ),
                    tier_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_applicants", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "verifications",
                schema: "kyc",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    applicant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_tier = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    provider = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    provider_level_name = table.Column<string>(
                        type: "character varying(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    review_answer = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    reject_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    reject_labels = table.Column<string[]>(type: "text[]", nullable: false),
                    provider_comment = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    reviewer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_verifications", x => x.id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "ix_kyc_reviews_verification_id",
                schema: "kyc",
                table: "kyc_reviews",
                column: "verification_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_applicants_provider_applicant_id",
                schema: "kyc",
                table: "applicants",
                column: "provider_applicant_id",
                unique: true,
                filter: "provider_applicant_id IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "ix_applicants_tier_expires_at",
                schema: "kyc",
                table: "applicants",
                column: "tier_expires_at"
            );

            migrationBuilder.CreateIndex(
                name: "ix_applicants_user_id",
                schema: "kyc",
                table: "applicants",
                column: "user_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "ix_verifications_applicant_id",
                schema: "kyc",
                table: "verifications",
                column: "applicant_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_verifications_applicant_id_target_tier",
                schema: "kyc",
                table: "verifications",
                columns: new[] { "applicant_id", "target_tier" },
                unique: true,
                filter: "status IN ('Initiated','Pending','InReview','ResubmissionRequested')"
            );

            migrationBuilder.CreateIndex(
                name: "ix_verifications_status_submitted_at",
                schema: "kyc",
                table: "verifications",
                columns: new[] { "status", "submitted_at" }
            );

            migrationBuilder.CreateIndex(
                name: "ix_verifications_user_id",
                schema: "kyc",
                table: "verifications",
                column: "user_id"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "applicants", schema: "kyc");

            migrationBuilder.DropTable(name: "verifications", schema: "kyc");

            migrationBuilder.DropIndex(name: "ix_kyc_reviews_verification_id", schema: "kyc", table: "kyc_reviews");

            migrationBuilder.DropColumn(name: "verification_id", schema: "kyc", table: "kyc_reviews");

            migrationBuilder.CreateTable(
                name: "kyc_profiles",
                schema: "kyc",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    decided_by = table.Column<Guid>(type: "uuid", nullable: true),
                    provider_reference = table.Column<string>(
                        type: "character varying(128)",
                        maxLength: 128,
                        nullable: true
                    ),
                    recheck_due_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    rejection_reason = table.Column<string>(
                        type: "character varying(1024)",
                        maxLength: 1024,
                        nullable: true
                    ),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    tier = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_kyc_profiles", x => x.id);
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
        }
    }
}
