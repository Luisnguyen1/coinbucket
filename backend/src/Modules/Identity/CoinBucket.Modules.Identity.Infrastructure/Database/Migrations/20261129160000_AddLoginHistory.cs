using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoinBucket.Modules.Identity.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddLoginHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "at", schema: "identity", table: "login_attempts");
            migrationBuilder.DropColumn(name: "browser", schema: "identity", table: "login_attempts");
            migrationBuilder.DropColumn(name: "email", schema: "identity", table: "login_attempts");
            migrationBuilder.DropColumn(name: "ip", schema: "identity", table: "login_attempts");
            migrationBuilder.DropColumn(name: "os", schema: "identity", table: "login_attempts");
            migrationBuilder.DropColumn(name: "success", schema: "identity", table: "login_attempts");
            migrationBuilder.DropColumn(name: "user_agent_fingerprint", schema: "identity", table: "login_attempts");

            migrationBuilder.AlterColumn<Guid>(
                name: "user_id",
                schema: "identity",
                table: "login_attempts",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<string>(
                name: "user_agent",
                schema: "identity",
                table: "login_attempts",
                type: "character varying(512)",
                maxLength: 512,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "failure_reason",
                schema: "identity",
                table: "login_attempts",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "device_name",
                schema: "identity",
                table: "login_attempts",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "city",
                schema: "identity",
                table: "login_attempts",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "country",
                schema: "identity",
                table: "login_attempts",
                type: "character varying(2)",
                maxLength: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "email_hash",
                schema: "identity",
                table: "login_attempts",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ip_address",
                schema: "identity",
                table: "login_attempts",
                type: "character varying(45)",
                maxLength: 45,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "method",
                schema: "identity",
                table: "login_attempts",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Password");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "occurred_at",
                schema: "identity",
                table: "login_attempts",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<Guid>(
                name: "session_id",
                schema: "identity",
                table: "login_attempts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "succeeded",
                schema: "identity",
                table: "login_attempts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "ix_login_attempts_user_id_occurred_at",
                schema: "identity",
                table: "login_attempts",
                columns: new[] { "user_id", "occurred_at" });

            migrationBuilder.CreateTable(
                name: "known_devices",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    device_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    first_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_known_devices", x => x.id);
                    table.ForeignKey(
                        name: "fk_known_devices_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_known_devices_user_id_device_hash",
                schema: "identity",
                table: "known_devices",
                columns: new[] { "user_id", "device_hash" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "known_devices", schema: "identity");

            migrationBuilder.DropColumn(name: "city", schema: "identity", table: "login_attempts");
            migrationBuilder.DropColumn(name: "country", schema: "identity", table: "login_attempts");
            migrationBuilder.DropColumn(name: "email_hash", schema: "identity", table: "login_attempts");
            migrationBuilder.DropColumn(name: "ip_address", schema: "identity", table: "login_attempts");
            migrationBuilder.DropColumn(name: "method", schema: "identity", table: "login_attempts");
            migrationBuilder.DropColumn(name: "occurred_at", schema: "identity", table: "login_attempts");
            migrationBuilder.DropColumn(name: "session_id", schema: "identity", table: "login_attempts");
            migrationBuilder.DropColumn(name: "succeeded", schema: "identity", table: "login_attempts");

            migrationBuilder.DropIndex(
                name: "ix_login_attempts_user_id_occurred_at",
                schema: "identity",
                table: "login_attempts");

            migrationBuilder.AlterColumn<Guid>(
                name: "user_id",
                schema: "identity",
                table: "login_attempts",
                type: "uuid",
                nullable: false,
                defaultValue: Guid.Empty,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "at",
                schema: "identity",
                table: "login_attempts",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));
            migrationBuilder.AddColumn<string>(name: "browser", schema: "identity", table: "login_attempts", type: "character varying(32)", maxLength: 32, nullable: true);
            migrationBuilder.AddColumn<string>(name: "email", schema: "identity", table: "login_attempts", type: "character varying(256)", maxLength: 256, nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<string>(name: "ip", schema: "identity", table: "login_attempts", type: "character varying(45)", maxLength: 45, nullable: true);
            migrationBuilder.AddColumn<string>(name: "os", schema: "identity", table: "login_attempts", type: "character varying(32)", maxLength: 32, nullable: true);
            migrationBuilder.AddColumn<bool>(name: "success", schema: "identity", table: "login_attempts", type: "boolean", nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<string>(name: "user_agent_fingerprint", schema: "identity", table: "login_attempts", type: "character varying(128)", maxLength: 128, nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_login_attempts_user_id_at",
                schema: "identity",
                table: "login_attempts",
                columns: new[] { "user_id", "at" });

            migrationBuilder.CreateIndex(
                name: "ix_login_attempts_user_id_user_agent_fingerprint",
                schema: "identity",
                table: "login_attempts",
                columns: new[] { "user_id", "user_agent_fingerprint" });
        }
    }
}
