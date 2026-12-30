using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace degra_parser_api.Migrations
{
    /// <summary>
    /// T1.6: source metadata from the degra list page (study mode, program, semester, active flag) on
    /// <c>schedules</c>. "Data" becomes nullable, because discovery adds a row before the sync downloads the PDF.
    /// Existing rows stay active, so they are still served and synced until discovery sees the list page.
    /// "SourceUrl" becomes unique; duplicate rows (same PDF) are removed first, the newest one is kept.
    /// </summary>
    public partial class AddScheduleSourceMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Data",
                table: "schedules",
                type: "jsonb",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "jsonb");

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "schedules",
                type: "boolean",
                nullable: false,
                defaultValue: true);  // existing rows are schedules being synced now

            migrationBuilder.AddColumn<string>(
                name: "Program",
                table: "schedules",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "SemesterNumber",
                table: "schedules",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "StudyMode",
                table: "schedules",
                type: "text",
                nullable: false,
                defaultValue: "");

            // Rows with the same URL are the same PDF; keep the newest, so the unique index can be created
            migrationBuilder.Sql("""
                DELETE FROM schedules s
                USING schedules newer
                WHERE s."SourceUrl" = newer."SourceUrl"
                  AND (s."UpdatedAt", s."Id") < (newer."UpdatedAt", newer."Id");
                """);

            migrationBuilder.CreateIndex(
                name: "IX_schedules_SourceUrl",
                table: "schedules",
                column: "SourceUrl",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_schedules_SourceUrl",
                table: "schedules");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "schedules");

            migrationBuilder.DropColumn(
                name: "Program",
                table: "schedules");

            migrationBuilder.DropColumn(
                name: "SemesterNumber",
                table: "schedules");

            migrationBuilder.DropColumn(
                name: "StudyMode",
                table: "schedules");

            // Rows without data are sources not downloaded yet: the old schema cannot hold them, and discovery
            // adds them again after the next Up. No default: '' is not valid jsonb.
            migrationBuilder.Sql("""DELETE FROM schedules WHERE "Data" IS NULL;""");

            migrationBuilder.AlterColumn<string>(
                name: "Data",
                table: "schedules",
                type: "jsonb",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "jsonb",
                oldNullable: true);
        }
    }
}
