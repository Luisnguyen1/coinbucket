using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoinBucket.Modules.Kyc.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddProviderWebhookEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "pk_kyc_webhook_events",
                schema: "kyc",
                table: "kyc_webhook_events");

            migrationBuilder.DropColumn(
                name: "payload_json",
                schema: "kyc",
                table: "kyc_webhook_events");

            migrationBuilder.DropColumn(
                name: "provider_reference",
                schema: "kyc",
                table: "kyc_webhook_events");

            migrationBuilder.RenameTable(
                name: "kyc_webhook_events",
                schema: "kyc",
                newName: "provider_webhook_events",
                newSchema: "kyc");

            migrationBuilder.AlterColumn<string>(
                name: "id",
                schema: "kyc",
                table: "provider_webhook_events",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(128)",
                oldMaxLength: 128);

            migrationBuilder.AddColumn<string>(
                name: "error",
                schema: "kyc",
                table: "provider_webhook_events",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "event_type",
                schema: "kyc",
                table: "provider_webhook_events",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "processed_at",
                schema: "kyc",
                table: "provider_webhook_events",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "provider",
                schema: "kyc",
                table: "provider_webhook_events",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "provider_applicant_id",
                schema: "kyc",
                table: "provider_webhook_events",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "status",
                schema: "kyc",
                table: "provider_webhook_events",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddPrimaryKey(
                name: "pk_provider_webhook_events",
                schema: "kyc",
                table: "provider_webhook_events",
                column: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "pk_provider_webhook_events",
                schema: "kyc",
                table: "provider_webhook_events");

            migrationBuilder.DropColumn(
                name: "error",
                schema: "kyc",
                table: "provider_webhook_events");

            migrationBuilder.DropColumn(
                name: "event_type",
                schema: "kyc",
                table: "provider_webhook_events");

            migrationBuilder.DropColumn(
                name: "processed_at",
                schema: "kyc",
                table: "provider_webhook_events");

            migrationBuilder.DropColumn(
                name: "provider",
                schema: "kyc",
                table: "provider_webhook_events");

            migrationBuilder.DropColumn(
                name: "provider_applicant_id",
                schema: "kyc",
                table: "provider_webhook_events");

            migrationBuilder.DropColumn(
                name: "status",
                schema: "kyc",
                table: "provider_webhook_events");

            migrationBuilder.RenameTable(
                name: "provider_webhook_events",
                schema: "kyc",
                newName: "kyc_webhook_events",
                newSchema: "kyc");

            migrationBuilder.AlterColumn<string>(
                name: "id",
                schema: "kyc",
                table: "kyc_webhook_events",
                type: "character varying(128)",
                maxLength: 128,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64);

            migrationBuilder.AddColumn<string>(
                name: "payload_json",
                schema: "kyc",
                table: "kyc_webhook_events",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "provider_reference",
                schema: "kyc",
                table: "kyc_webhook_events",
                type: "character varying(128)",
                maxLength: 128,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddPrimaryKey(
                name: "pk_kyc_webhook_events",
                schema: "kyc",
                table: "kyc_webhook_events",
                column: "id");
        }
    }
}
