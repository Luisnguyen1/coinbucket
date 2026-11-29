using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoinBucket.Modules.Identity.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddApiKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Existing API keys use old cipher/shape; incompatible with SEC-005 secret protector.
            migrationBuilder.Sql("""DELETE FROM identity.api_keys;""");

            migrationBuilder.DropColumn(name: "can_read", schema: "identity", table: "api_keys");
            migrationBuilder.DropColumn(name: "can_trade", schema: "identity", table: "api_keys");
            migrationBuilder.DropColumn(name: "can_withdraw", schema: "identity", table: "api_keys");
            migrationBuilder.DropColumn(name: "requires2fa", schema: "identity", table: "api_keys");
            migrationBuilder.DropColumn(name: "secret_cipher", schema: "identity", table: "api_keys");

            migrationBuilder.AlterColumn<string>(
                name: "label",
                schema: "identity",
                table: "api_keys",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64);

            migrationBuilder.AlterColumn<string>(
                name: "key_id",
                schema: "identity",
                table: "api_keys",
                type: "character varying(36)",
                maxLength: 36,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64);

            migrationBuilder.Sql(
                """ALTER TABLE identity.api_keys ALTER COLUMN ip_whitelist TYPE text[] USING ARRAY[]::text[];"""
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "expires_at",
                schema: "identity",
                table: "api_keys",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "last_used_ip",
                schema: "identity",
                table: "api_keys",
                type: "character varying(45)",
                maxLength: 45,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "scopes",
                schema: "identity",
                table: "api_keys",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<byte[]>(
                name: "secret_ciphertext",
                schema: "identity",
                table: "api_keys",
                type: "bytea",
                nullable: false,
                defaultValue: Array.Empty<byte>());
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM identity.api_keys;""");

            migrationBuilder.DropColumn(name: "expires_at", schema: "identity", table: "api_keys");
            migrationBuilder.DropColumn(name: "last_used_ip", schema: "identity", table: "api_keys");
            migrationBuilder.DropColumn(name: "scopes", schema: "identity", table: "api_keys");
            migrationBuilder.DropColumn(name: "secret_ciphertext", schema: "identity", table: "api_keys");

            migrationBuilder.AlterColumn<string>(
                name: "label",
                schema: "identity",
                table: "api_keys",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<string>(
                name: "key_id",
                schema: "identity",
                table: "api_keys",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(36)",
                oldMaxLength: 36);

            migrationBuilder.Sql(
                """ALTER TABLE identity.api_keys ALTER COLUMN ip_whitelist TYPE character varying(1024) USING COALESCE(to_jsonb(ip_whitelist)::text, '[]');"""
            );

            migrationBuilder.AddColumn<bool>(name: "can_read", schema: "identity", table: "api_keys", type: "boolean", nullable: false, defaultValue: true);
            migrationBuilder.AddColumn<bool>(name: "can_trade", schema: "identity", table: "api_keys", type: "boolean", nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<bool>(name: "can_withdraw", schema: "identity", table: "api_keys", type: "boolean", nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<bool>(name: "requires2fa", schema: "identity", table: "api_keys", type: "boolean", nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<string>(name: "secret_cipher", schema: "identity", table: "api_keys", type: "text", nullable: false, defaultValue: "");
        }
    }
}
