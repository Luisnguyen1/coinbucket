using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoinBucket.Modules.Ledger.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class InitialLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "ledger");

            migrationBuilder.CreateTable(
                name: "accounts",
                schema: "ledger",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    asset_code = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    purpose = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    balance = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_accounts", x => x.id);
                    table.CheckConstraint("ck_accounts_balance_non_negative", "owner_user_id IS NULL OR balance >= 0");
                }
            );

            migrationBuilder.CreateTable(
                name: "adjustments",
                schema: "ledger",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    asset_code = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    reason = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    ticket_ref = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    decided_by = table.Column<Guid>(type: "uuid", nullable: true),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    applied_entry_id = table.Column<Guid>(type: "uuid", nullable: true),
                    failure_reason = table.Column<string>(
                        type: "character varying(512)",
                        maxLength: 512,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_adjustments", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "assets",
                schema: "ledger",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    precision = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_assets", x => x.code);
                }
            );

            migrationBuilder.CreateTable(
                name: "integrity_checks",
                schema: "ledger",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    checked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    healthy = table.Column<bool>(type: "boolean", nullable: false),
                    assets_checked = table.Column<int>(type: "integer", nullable: false),
                    drift_json = table.Column<string>(type: "jsonb", nullable: true),
                    duration_ms = table.Column<int>(type: "integer", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_integrity_checks", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "journal_entries",
                schema: "ledger",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    reference_type = table.Column<string>(
                        type: "character varying(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    reference_id = table.Column<Guid>(type: "uuid", nullable: false),
                    idempotency_key = table.Column<string>(
                        type: "character varying(128)",
                        maxLength: 128,
                        nullable: true
                    ),
                    memo = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    actor_type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_journal_entries", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "postings",
                schema: "ledger",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    journal_entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    asset_code = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_postings", x => x.id);
                    table.CheckConstraint("ck_postings_amount_non_zero", "amount <> 0");
                    table.ForeignKey(
                        name: "fk_postings_journal_entries_journal_entry_id",
                        column: x => x.journal_entry_id,
                        principalSchema: "ledger",
                        principalTable: "journal_entries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "ix_accounts_owner_user_id",
                schema: "ledger",
                table: "accounts",
                column: "owner_user_id"
            );

            // Unique per (owner, purpose, asset) with NULL owners (system accounts) counting as equal:
            // a plain unique index treats NULLs as distinct, which would allow duplicate system accounts.
            migrationBuilder.Sql(
                """
                CREATE UNIQUE INDEX ix_accounts_owner_user_id_purpose_asset_code
                    ON ledger.accounts (owner_user_id, purpose, asset_code) NULLS NOT DISTINCT;
                """
            );

            migrationBuilder.CreateIndex(
                name: "ix_adjustments_status",
                schema: "ledger",
                table: "adjustments",
                column: "status"
            );

            migrationBuilder.CreateIndex(
                name: "ix_adjustments_target_user_id",
                schema: "ledger",
                table: "adjustments",
                column: "target_user_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_integrity_checks_checked_at",
                schema: "ledger",
                table: "integrity_checks",
                column: "checked_at"
            );

            migrationBuilder.CreateIndex(
                name: "ix_journal_entries_idempotency_key",
                schema: "ledger",
                table: "journal_entries",
                column: "idempotency_key",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "ix_journal_entries_occurred_at",
                schema: "ledger",
                table: "journal_entries",
                column: "occurred_at"
            );

            migrationBuilder.CreateIndex(
                name: "ix_journal_entries_reference_type_reference_id",
                schema: "ledger",
                table: "journal_entries",
                columns: new[] { "reference_type", "reference_id" }
            );

            migrationBuilder.CreateIndex(
                name: "ix_postings_account_id",
                schema: "ledger",
                table: "postings",
                column: "account_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_postings_journal_entry_id_account_id",
                schema: "ledger",
                table: "postings",
                columns: new[] { "journal_entry_id", "account_id" }
            );

            // LED-001 seed: the assets the ledger accepts at launch (precisions per ADR-0005).
            migrationBuilder.InsertData(
                schema: "ledger",
                table: "assets",
                columns: new[] { "code", "name", "precision", "is_active" },
                values: new object[,]
                {
                    { "BTC", "Bitcoin", 8, true },
                    { "ETH", "Ethereum", 8, true },
                    { "USDT", "Tether", 6, true },
                    { "USDC", "USD Coin", 6, true },
                }
            );

            // LED-001 backstops, same approach as the audit module's append-only enforcement:
            // triggers raise for every role including the table owner, so rows can only be INSERTed.
            migrationBuilder.Sql("REVOKE UPDATE, DELETE ON TABLE ledger.postings FROM PUBLIC;");
            migrationBuilder.Sql("REVOKE UPDATE, DELETE ON TABLE ledger.journal_entries FROM PUBLIC;");

            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION ledger.reject_mutation() RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'ledger.% is append-only: % rejected', TG_TABLE_NAME, TG_OP
                        USING ERRCODE = 'check_violation';
                END;
                $$ LANGUAGE plpgsql;

                DROP TRIGGER IF EXISTS postings_append_only ON ledger.postings;
                CREATE TRIGGER postings_append_only
                    BEFORE UPDATE OR DELETE ON ledger.postings
                    FOR EACH ROW EXECUTE FUNCTION ledger.reject_mutation();

                DROP TRIGGER IF EXISTS journal_entries_append_only ON ledger.journal_entries;
                CREATE TRIGGER journal_entries_append_only
                    BEFORE UPDATE OR DELETE ON ledger.journal_entries
                    FOR EACH ROW EXECUTE FUNCTION ledger.reject_mutation();
                """
            );

            // LED-001 database-level zero-sum invariant: every journal entry's postings must sum to
            // zero PER ASSET and number at least two. A DEFERRED constraint trigger checks at COMMIT,
            // when every posting of the entry has been inserted (EF batches inserts, so a statement
            // trigger would validate half-written entries).
            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION ledger.postings_entry_balanced() RETURNS trigger AS $$
                DECLARE
                    entry uuid := NEW.journal_entry_id;
                    posting_count int;
                    bad_asset text;
                BEGIN
                    SELECT count(*) INTO posting_count FROM ledger.postings WHERE journal_entry_id = entry;
                    IF posting_count < 2 THEN
                        RAISE EXCEPTION 'journal entry % must have at least two postings', entry
                            USING ERRCODE = 'check_violation';
                    END IF;

                    SELECT p.asset_code INTO bad_asset
                    FROM ledger.postings p
                    WHERE p.journal_entry_id = entry
                    GROUP BY p.asset_code
                    HAVING SUM(p.amount) <> 0
                    LIMIT 1;

                    IF bad_asset IS NOT NULL THEN
                        RAISE EXCEPTION 'journal entry % does not sum to zero for asset %', entry, bad_asset
                            USING ERRCODE = 'check_violation';
                    END IF;

                    RETURN NULL;
                END;
                $$ LANGUAGE plpgsql;

                DROP TRIGGER IF EXISTS postings_entry_balanced ON ledger.postings;
                CREATE CONSTRAINT TRIGGER postings_entry_balanced
                    AFTER INSERT ON ledger.postings
                    DEFERRABLE INITIALLY DEFERRED
                    FOR EACH ROW EXECUTE FUNCTION ledger.postings_entry_balanced();
                """
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "accounts", schema: "ledger");

            migrationBuilder.DropTable(name: "adjustments", schema: "ledger");

            migrationBuilder.DropTable(name: "assets", schema: "ledger");

            migrationBuilder.DropTable(name: "integrity_checks", schema: "ledger");

            migrationBuilder.DropTable(name: "postings", schema: "ledger");

            migrationBuilder.DropTable(name: "journal_entries", schema: "ledger");
        }
    }
}
