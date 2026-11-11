using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoinBucket.Modules.Audit.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class InitialAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "audit");

            migrationBuilder.CreateTable(
                name: "audit_entries",
                schema: "audit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    action = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    subject_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: true),
                    ip_address = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    user_agent = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    before_json = table.Column<string>(type: "jsonb", nullable: true),
                    after_json = table.Column<string>(type: "jsonb", nullable: true),
                    previous_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_entries", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "user_anonymizations",
                schema: "audit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    original_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    anonymous_id = table.Column<Guid>(type: "uuid", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_anonymizations", x => x.id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_action",
                schema: "audit",
                table: "audit_entries",
                column: "action"
            );

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_actor_user_id",
                schema: "audit",
                table: "audit_entries",
                column: "actor_user_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_occurred_at",
                schema: "audit",
                table: "audit_entries",
                column: "occurred_at"
            );

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_subject_type_subject_id",
                schema: "audit",
                table: "audit_entries",
                columns: new[] { "subject_type", "subject_id" }
            );

            migrationBuilder.CreateIndex(
                name: "ix_user_anonymizations_anonymous_id",
                schema: "audit",
                table: "user_anonymizations",
                column: "anonymous_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "ix_user_anonymizations_original_user_id",
                schema: "audit",
                table: "user_anonymizations",
                column: "original_user_id",
                unique: true
            );

            // AUD-001: append-only enforcement at the database level.
            //
            // A plain "REVOKE UPDATE, DELETE ... FROM <app role>" is NOT sufficient here: in dev and in the
            // integration-test containers the application connects as the table OWNER ("coinbucket"), and
            // PostgreSQL owners always hold implicit full rights on their tables regardless of REVOKE.
            // The robust option is a trigger that raises on UPDATE/DELETE — it fires for every role,
            // including the owner (only a deliberate "ALTER TABLE ... DISABLE TRIGGER" by a superuser/owner
            // can bypass it, which would itself be tamper-evident via the hash chain). The REVOKE from
            // PUBLIC stays as defense-in-depth for any non-owner role that may connect later.
            migrationBuilder.Sql("REVOKE UPDATE, DELETE ON TABLE audit.audit_entries FROM PUBLIC;");

            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION audit.audit_entries_reject_mutation() RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'audit.audit_entries is append-only: % on id % rejected', TG_OP, OLD.id
                        USING ERRCODE = 'check_violation';
                END;
                $$ LANGUAGE plpgsql;
                """
            );

            migrationBuilder.Sql(
                """
                DROP TRIGGER IF EXISTS audit_entries_append_only ON audit.audit_entries;
                CREATE TRIGGER audit_entries_append_only
                    BEFORE UPDATE OR DELETE ON audit.audit_entries
                    FOR EACH ROW EXECUTE FUNCTION audit.audit_entries_reject_mutation();
                """
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "audit_entries", schema: "audit");

            migrationBuilder.DropTable(name: "user_anonymizations", schema: "audit");
        }
    }
}
