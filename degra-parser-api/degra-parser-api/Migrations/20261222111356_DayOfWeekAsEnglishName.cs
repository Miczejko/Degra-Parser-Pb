using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace degra_parser_api.Migrations
{
    /// <summary>
    /// Data-only migration for T1.2: the parser now writes the day of week as an English enum name
    /// ("Monday") instead of a Polish string ("Poniedziałek"). Stored schedules in schedules."Data" (jsonb)
    /// are rewritten so the new code can read them, and ContentHash is cleared so the next sync
    /// re-parses every PDF with the new parser. The schema does not change.
    /// </summary>
    public partial class DayOfWeekAsEnglishName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RenameDays(from: "pl", to: "en"));
            migrationBuilder.Sql("""UPDATE schedules SET "ContentHash" = '';""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RenameDays(from: "en", to: "pl"));
        }

        /// <summary>
        /// Builds an UPDATE that rewrites "day" in every element of "Data"->'entries'.
        /// <paramref name="from"/> and <paramref name="to"/> are column names of the mapping table: "pl" or "en".
        /// </summary>
        /// <remarks>
        /// How the query works, for each row of schedules:
        /// 1. jsonb_array_elements ... WITH ORDINALITY splits the entries array into rows e, keeping the position ord.
        /// 2. JOIN with the mapping table finds the new name. A day already in the target language maps to itself
        ///    (so running the update twice is harmless). An entry with an unknown day (old "Nieznany") has no match
        ///    and is dropped, which is what the new parser does with such blocks; otherwise it would break reading
        ///    the whole schedule.
        /// 3. jsonb_set(e, '{day}', ...) replaces the day in the entry; jsonb_agg ... ORDER BY ord rebuilds the array
        ///    in the original order; COALESCE turns "no entries left" into [] instead of NULL.
        /// 4. The outer jsonb_set puts the new array back into "Data". Rows without an entries array are skipped.
        /// </remarks>
        private static string RenameDays(string from, string to) => $$"""
            UPDATE schedules s
            SET "Data" = jsonb_set(s."Data", '{entries}', COALESCE((
                    SELECT jsonb_agg(jsonb_set(t.e, '{day}', to_jsonb(m.{{to}})) ORDER BY t.ord)
                    FROM jsonb_array_elements(s."Data"->'entries') WITH ORDINALITY AS t(e, ord)
                    JOIN (VALUES
                            ('Poniedziałek', 'Monday'),
                            ('Wtorek',       'Tuesday'),
                            ('Środa',        'Wednesday'),
                            ('Czwartek',     'Thursday'),
                            ('Piątek',       'Friday'),
                            ('Sobota',       'Saturday'),
                            ('Niedziela',    'Sunday')
                         ) AS m(pl, en)
                      ON t.e->>'day' IN (m.{{from}}, m.{{to}})
                ), '[]'::jsonb))
            WHERE jsonb_typeof(s."Data"->'entries') = 'array';
            """;
    }
}
