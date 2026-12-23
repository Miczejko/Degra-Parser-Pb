using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace degra_parser_api.Migrations
{
    /// <summary>
    /// Data-only migration for T1.3: the parser replaced ClassEntry.Part (null / 1 = top-left triangle /
    /// 2 = bottom-right triangle) with WeekPattern ("Every" / "WeekI" / "WeekII"). Stored schedules in
    /// schedules."Data" (jsonb) are rewritten with the default mapping (top-left = week I), and ContentHash is
    /// cleared so the next sync re-parses every PDF: that applies the configured triangle week overrides and fixes
    /// cells with a single triangle, which the old parser stored as weekly classes. The schema does not change.
    /// </summary>
    public partial class WeekPatternFromPart : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // An entry that already has no "part" is left as it is, so running this twice is harmless.
            migrationBuilder.Sql(RewriteEntries("""
                CASE WHEN t.e->'part' IS NULL THEN t.e
                     ELSE (t.e - 'part') || jsonb_build_object('weekPattern',
                          CASE t.e->>'part' WHEN '1' THEN 'WeekI' WHEN '2' THEN 'WeekII' ELSE 'Every' END)
                END
                """));
            migrationBuilder.Sql("""UPDATE schedules SET "ContentHash" = '';""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Old code reads "part"; a missing or unknown weekPattern becomes a weekly class (part = null).
            migrationBuilder.Sql(RewriteEntries("""
                CASE WHEN t.e->'weekPattern' IS NULL AND t.e->'part' IS NOT NULL THEN t.e
                     ELSE (t.e - 'weekPattern') || jsonb_build_object('part',
                          CASE t.e->>'weekPattern' WHEN 'WeekI' THEN 1 WHEN 'WeekII' THEN 2 END)
                END
                """));
            migrationBuilder.Sql("""UPDATE schedules SET "ContentHash" = '';""");
        }

        /// <summary>
        /// Builds an UPDATE that replaces every element e of "Data"->'entries' with <paramref name="newEntry"/>
        /// (an SQL expression over t.e), keeping the order (same technique as DayOfWeekAsEnglishName).
        /// </summary>
        /// <remarks>
        /// t.e->'part' is SQL NULL only when the key is missing; a JSON null ("part": null) is a jsonb 'null',
        /// for which t.e->>'part' is SQL NULL, so it falls through to 'Every'.
        /// </remarks>
        private static string RewriteEntries(string newEntry) => $$"""
            UPDATE schedules s
            SET "Data" = jsonb_set(s."Data", '{entries}', COALESCE((
                    SELECT jsonb_agg({{newEntry}} ORDER BY t.ord)
                    FROM jsonb_array_elements(s."Data"->'entries') WITH ORDINALITY AS t(e, ord)
                ), '[]'::jsonb))
            WHERE jsonb_typeof(s."Data"->'entries') = 'array';
            """;
    }
}
