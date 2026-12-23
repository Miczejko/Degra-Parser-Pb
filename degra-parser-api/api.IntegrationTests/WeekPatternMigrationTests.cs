using degra.parser;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

/// <summary>
/// Checks the data migration WeekPatternFromPart on a database that already holds schedules written by the old
/// parser ("part": null / 1 / 2). Same approach as DayOfWeekMigrationTests: step back to the migration before ours,
/// insert old-format JSON with raw SQL, migrate forward and read the row through EF like the API does.
/// Own container (IClassFixture), so moving the schema back and forth does not affect other tests.
/// </summary>
public class WeekPatternMigrationTests(PostgresFixture fx) : IClassFixture<PostgresFixture>
{
    private const string MigrationBefore = "20261222111356_DayOfWeekAsEnglishName";
    private const string OurMigration = "20261223143310_WeekPatternFromPart";

    private const string OldData = """
        {
          "title": "test", "updatedAt": "0", "timeSlots": [], "groups": [], "warnings": [],
          "entries": [
            { "day": "Tuesday", "start": "14:00", "end": "15:30", "subject": "Systemy mobilne", "subjectShort": "SM",
              "type": "Wykład", "room": "B5", "teacher": "Skoczylas", "group": "W 1", "part": 1 },
            { "day": "Tuesday", "start": "14:00", "end": "15:30", "subject": "Systemy mobilne", "subjectShort": "SM",
              "type": "Wykład", "room": "B5", "teacher": "Kużelewska", "group": "W 1", "part": 2 },
            { "day": "Monday", "start": "08:30", "end": "10:00", "subject": "Analiza", "subjectShort": null,
              "type": "Wykład", "room": "B5", "teacher": null, "group": null, "part": null }
          ]
        }
        """;

    private async Task<Guid> InsertOldScheduleAsync()
    {
        var id = Guid.NewGuid();
        await using var db = fx.CreateContext();
        await db.Database.GetService<IMigrator>().MigrateAsync(MigrationBefore);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO schedules ("Id", "Title", "UpdatedAt", "Data", "SourceUrl", "ContentHash")
            VALUES ({id}, 'ISI 5', now(), {OldData}::jsonb, {$"https://example.com/{id}.pdf"}, 'ABC123')
            """);
        return id;
    }

    private async Task MigrateAsync(string? target = null)
    {
        await using var db = fx.CreateContext();
        await db.Database.GetService<IMigrator>().MigrateAsync(target);
    }

    private async Task<List<string?>> RawEntryFieldAsync(Guid id, string field)
    {
        await using var db = fx.CreateContext();
        return await db.Database
            .SqlQuery<string?>($"""
                SELECT e->>{field} AS "Value"
                FROM schedules, jsonb_array_elements("Data"->'entries') WITH ORDINALITY AS t(e, ord)
                WHERE "Id" = {id}
                ORDER BY ord
                """)
            .ToListAsync();
    }

    [Fact]
    public async Task Part_becomes_week_pattern()
    {
        var id = await InsertOldScheduleAsync();

        await MigrateAsync();

        await using var db = fx.CreateContext();
        var schedule = await db.Schedules.SingleAsync(s => s.Id == id);
        Assert.Equal([WeekPattern.WeekI, WeekPattern.WeekII, WeekPattern.Every],
            schedule.Data.Entries.Select(e => e.WeekPattern));
        Assert.Equal(["Skoczylas", "Kużelewska", null], schedule.Data.Entries.Select(e => e.Teacher)); // order and fields kept
    }

    [Fact]
    public async Task Part_key_is_removed_from_stored_json()
    {
        var id = await InsertOldScheduleAsync();

        await MigrateAsync();

        await using var db = fx.CreateContext();
        var withPart = await db.Database
            .SqlQuery<int>($"""
                SELECT count(*)::int AS "Value"
                FROM schedules, jsonb_array_elements("Data"->'entries') AS e
                WHERE "Id" = {id} AND e ? 'part'
                """)
            .SingleAsync();
        Assert.Equal(0, withPart);
        Assert.Equal(["WeekI", "WeekII", "Every"], await RawEntryFieldAsync(id, "weekPattern"));
    }

    [Fact]
    public async Task Content_hash_is_cleared_so_next_sync_reparses()
    {
        var id = await InsertOldScheduleAsync();

        await MigrateAsync();

        await using var db = fx.CreateContext();
        Assert.Equal("", (await db.Schedules.SingleAsync(s => s.Id == id)).ContentHash);
    }

    [Fact]
    public async Task Down_restores_part()
    {
        var id = await InsertOldScheduleAsync();
        await MigrateAsync(OurMigration);

        await MigrateAsync(MigrationBefore);

        Assert.Equal(["1", "2", null], await RawEntryFieldAsync(id, "part"));
        Assert.Equal([null, null, null], await RawEntryFieldAsync(id, "weekPattern"));
    }

    [Fact]
    public async Task Running_up_twice_changes_nothing()
    {
        var id = await InsertOldScheduleAsync();
        await MigrateAsync(OurMigration);

        // Apply the Up SQL a second time on the already migrated row (idempotency)
        await using (var db = fx.CreateContext())
        {
            var migration = new degra_parser_api.Migrations.WeekPatternFromPart();
            var sql = migration.UpOperations.OfType<SqlOperation>().Select(o => o.Sql).ToList();
            foreach (var statement in sql)
                // ExecuteSqlRaw treats { } as format placeholders; the jsonb path '{entries}' must be escaped
                await db.Database.ExecuteSqlRawAsync(statement.Replace("{", "{{").Replace("}", "}}"));
        }

        Assert.Equal(["WeekI", "WeekII", "Every"], await RawEntryFieldAsync(id, "weekPattern"));
    }
}
