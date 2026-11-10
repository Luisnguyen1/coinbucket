using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoinBucket.Modules.Identity.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddUserPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "pref_currency",
                schema: "identity",
                table: "users",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "USD"
            );

            migrationBuilder.AddColumn<string>(
                name: "pref_theme",
                schema: "identity",
                table: "users",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "system"
            );

            migrationBuilder.AddColumn<string>(
                name: "pref_time_zone",
                schema: "identity",
                table: "users",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "UTC"
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at",
                schema: "identity",
                table: "users",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "pref_currency", schema: "identity", table: "users");

            migrationBuilder.DropColumn(name: "pref_theme", schema: "identity", table: "users");

            migrationBuilder.DropColumn(name: "pref_time_zone", schema: "identity", table: "users");

            migrationBuilder.DropColumn(name: "updated_at", schema: "identity", table: "users");
        }
    }
}
