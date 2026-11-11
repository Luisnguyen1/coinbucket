using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoinBucket.Modules.Identity.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountSecurity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "anti_phishing_code",
                schema: "identity",
                table: "users",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "two_factor_secret",
                schema: "identity",
                table: "users",
                type: "text",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "browser",
                schema: "identity",
                table: "refresh_tokens",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "device_name",
                schema: "identity",
                table: "refresh_tokens",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "ip_address",
                schema: "identity",
                table: "refresh_tokens",
                type: "character varying(45)",
                maxLength: 45,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "os",
                schema: "identity",
                table: "refresh_tokens",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "user_agent_fingerprint",
                schema: "identity",
                table: "refresh_tokens",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "api_keys",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    label = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    secret_cipher = table.Column<string>(type: "text", nullable: false),
                    can_read = table.Column<bool>(type: "boolean", nullable: false),
                    can_trade = table.Column<bool>(type: "boolean", nullable: false),
                    can_withdraw = table.Column<bool>(type: "boolean", nullable: false),
                    ip_whitelist = table.Column<string>(
                        type: "character varying(1024)",
                        maxLength: 1024,
                        nullable: false
                    ),
                    requires2fa = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_api_keys", x => x.id);
                    table.ForeignKey(
                        name: "fk_api_keys_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "login_attempts",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    device_name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    browser = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    os = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    user_agent_fingerprint = table.Column<string>(
                        type: "character varying(128)",
                        maxLength: 128,
                        nullable: true
                    ),
                    user_agent = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    success = table.Column<bool>(type: "boolean", nullable: false),
                    failure_reason = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_login_attempts", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "recovery_codes",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_recovery_codes", x => x.id);
                    table.ForeignKey(
                        name: "fk_recovery_codes_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "ix_api_keys_key_id",
                schema: "identity",
                table: "api_keys",
                column: "key_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "ix_api_keys_user_id",
                schema: "identity",
                table: "api_keys",
                column: "user_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_login_attempts_user_id_at",
                schema: "identity",
                table: "login_attempts",
                columns: new[] { "user_id", "at" }
            );

            migrationBuilder.CreateIndex(
                name: "ix_login_attempts_user_id_user_agent_fingerprint",
                schema: "identity",
                table: "login_attempts",
                columns: new[] { "user_id", "user_agent_fingerprint" }
            );

            migrationBuilder.CreateIndex(
                name: "ix_recovery_codes_user_id",
                schema: "identity",
                table: "recovery_codes",
                column: "user_id"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "api_keys", schema: "identity");

            migrationBuilder.DropTable(name: "login_attempts", schema: "identity");

            migrationBuilder.DropTable(name: "recovery_codes", schema: "identity");

            migrationBuilder.DropColumn(name: "anti_phishing_code", schema: "identity", table: "users");

            migrationBuilder.DropColumn(name: "two_factor_secret", schema: "identity", table: "users");

            migrationBuilder.DropColumn(name: "browser", schema: "identity", table: "refresh_tokens");

            migrationBuilder.DropColumn(name: "device_name", schema: "identity", table: "refresh_tokens");

            migrationBuilder.DropColumn(name: "ip_address", schema: "identity", table: "refresh_tokens");

            migrationBuilder.DropColumn(name: "os", schema: "identity", table: "refresh_tokens");

            migrationBuilder.DropColumn(name: "user_agent_fingerprint", schema: "identity", table: "refresh_tokens");
        }
    }
}
