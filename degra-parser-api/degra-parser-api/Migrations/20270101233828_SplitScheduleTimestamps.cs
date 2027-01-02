using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace degra_parser_api.Migrations
{
    /// <summary>
    /// T1.7: "UpdatedAt" becomes "SyncedAt" (content last changed), next to the new "CheckedAt" (last successful
    /// check) and "LastError". The column is renamed, not dropped and added as EF scaffolds it, to keep the values.
    /// Rows without data were never synced, their "UpdatedAt" was the time of discovery, so it is cleared.
    /// </summary>
    public partial class SplitScheduleTimestamps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                table: "schedules",
                newName: "SyncedAt");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "SyncedAt",
                table: "schedules",
                type: "timestamp with time zone",
                nullable: true,
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone");

            migrationBuilder.Sql("""UPDATE schedules SET "SyncedAt" = NULL WHERE "Data" IS NULL;""");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CheckedAt",
                table: "schedules",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastError",
                table: "schedules",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CheckedAt",
                table: "schedules");

            migrationBuilder.DropColumn(
                name: "LastError",
                table: "schedules");

            // The old column is required
            migrationBuilder.Sql("""UPDATE schedules SET "SyncedAt" = now() WHERE "SyncedAt" IS NULL;""");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "SyncedAt",
                table: "schedules",
                type: "timestamp with time zone",
                nullable: false,
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone",
                oldNullable: true);

            migrationBuilder.RenameColumn(
                name: "SyncedAt",
                table: "schedules",
                newName: "UpdatedAt");
        }
    }
}
