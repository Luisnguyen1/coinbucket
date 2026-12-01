using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoinBucket.Modules.Identity.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddUserSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "session_id",
                schema: "identity",
                table: "refresh_tokens",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "user_sessions",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ip_address = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    user_agent = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    device_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    device_type = table.Column<int>(type: "integer", nullable: false),
                    country = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    revoked_reason = table.Column<int>(type: "integer", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_sessions", x => x.id);
                    table.ForeignKey(
                        name: "fk_user_sessions_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "ix_refresh_tokens_session_id",
                schema: "identity",
                table: "refresh_tokens",
                column: "session_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_user_sessions_user_id",
                schema: "identity",
                table: "user_sessions",
                column: "user_id"
            );

            // Backfill: drop dead tokens, create one session per remaining valid token, link each token.
            // Done before the NOT NULL + FK steps so databases with existing tokens migrate cleanly.
            migrationBuilder.Sql(
                """
                DELETE FROM identity.refresh_tokens
                WHERE revoked_at IS NOT NULL OR expires_at <= NOW();

                CREATE TEMP TABLE cb_session_backfill (token_id uuid NOT NULL, session_id uuid NOT NULL) ON COMMIT DROP;

                INSERT INTO cb_session_backfill (token_id, session_id)
                SELECT id, gen_random_uuid() FROM identity.refresh_tokens;

                INSERT INTO identity.user_sessions (
                    id, user_id, created_at, last_seen_at, ip_address, user_agent,
                    device_name, device_type, country, city
                )
                SELECT b.session_id, t.user_id, t.created_at, t.created_at, t.ip_address, NULL,
                       t.device_name, 3, NULL, NULL
                FROM cb_session_backfill b
                JOIN identity.refresh_tokens t ON t.id = b.token_id;

                UPDATE identity.refresh_tokens t
                SET session_id = b.session_id
                FROM cb_session_backfill b
                WHERE b.token_id = t.id;

                DROP TABLE cb_session_backfill;
                """
            );

            migrationBuilder.AlterColumn<Guid>(
                name: "session_id",
                schema: "identity",
                table: "refresh_tokens",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true
            );

            migrationBuilder.AddForeignKey(
                name: "fk_refresh_tokens_user_sessions_session_id",
                schema: "identity",
                table: "refresh_tokens",
                column: "session_id",
                principalSchema: "identity",
                principalTable: "user_sessions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_refresh_tokens_user_sessions_session_id",
                schema: "identity",
                table: "refresh_tokens"
            );

            migrationBuilder.DropTable(name: "user_sessions", schema: "identity");

            migrationBuilder.DropIndex(
                name: "ix_refresh_tokens_session_id",
                schema: "identity",
                table: "refresh_tokens"
            );

            migrationBuilder.DropColumn(name: "session_id", schema: "identity", table: "refresh_tokens");
        }
    }
}
