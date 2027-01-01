using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

/// <summary>
/// Checks the data migration DayOfWeekAsEnglishName on a database that already holds schedules
/// written by the old parser (Polish day names).
///
/// Each test: the fixture has migrated the database to the latest version; the test steps back to the
/// migration before ours, inserts old-format JSON with raw SQL (the current model cannot write Polish day
/// names any more), migrates forward again and reads the row through EF like the API does.
/// The class has its own container (IClassFixture), so moving the schema back and forth does not affect other tests.
/// </summary>
public class DayOfWeekMigrationTests(PostgresFixture fx) : IClassFixture<PostgresFixture>
{
    private const string MigrationBefore = "20261128162814_addurl";
    private const string OurMigration = "20261222111356_DayOfWeekAsEnglishName";

    // A schedule as the old parser stored it: camelCase JSON with Polish day names.
    private const string OldData = """
        {
          "title": "test", "updatedAt": "0", "timeSlots": [], "groups": [], "warnings": [],
          "entries": [
            { "day": "Środa", "start": "10:15", "end": "11:45", "subject": "Fizyka", "subjectShort": null,
              "type": "Wykład", "room": "B5", "teacher": null, "group": null, "part": null },
            { "day": "Poniedziałek", "start": "08:30", "end": "10:00", "subject": "Analiza", "subjectShort": null,
              "type": "Wykład", "room": "B5", "teacher": null, "group": null, "part": null },
            { "day": "Nieznany", "start": "12:00", "end": "13:30", "subject": "Zgubione", "subjectShort": null,
              "type": "Wykład", "room": null, "teacher": null, "group": null, "part": null }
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
            VALUES ({id}, 'ISI 1', now(), {OldData}::jsonb, {$"https://example.com/{id}.pdf"}, 'ABC123')
            """);
        return id;
    }

    private async Task MigrateAsync(string? target = null)
    {
        await using var db = fx.CreateContext();
        await db.Database.GetService<IMigrator>().MigrateAsync(target);
    }

    [Fact]
    public async Task Polish_day_names_are_readable_after_migration()
    {
        var id = await InsertOldScheduleAsync();

        await MigrateAsync();

        await using var db = fx.CreateContext();
        var schedule = await db.Schedules.SingleAsync(s => s.Id == id); // threw JsonException before the migration
        Assert.Equal([DayOfWeek.Wednesday, DayOfWeek.Monday], schedule.Data.Entries.Select(e => e.Day));
        Assert.Equal(["Fizyka", "Analiza"], schedule.Data.Entries.Select(e => e.Subject)); // order kept
        Assert.Equal("B5", schedule.Data.Entries[0].Room);                                  // other fields kept
    }

    [Fact]
    public async Task Entry_with_unknown_day_is_dropped()
    {
        var id = await InsertOldScheduleAsync();

        await MigrateAsync();

        await using var db = fx.CreateContext();
        var schedule = await db.Schedules.SingleAsync(s => s.Id == id);
        Assert.DoesNotContain("Zgubione", schedule.Data.Entries.Select(e => e.Subject));
    }

    [Fact]
    public async Task Content_hash_is_cleared_so_next_sync_reparses()
    {
        var id = await InsertOldScheduleAsync();

        await MigrateAsync();

        await using var db = fx.CreateContext();
        var schedule = await db.Schedules.SingleAsync(s => s.Id == id);
        Assert.Equal("", schedule.ContentHash);
    }

    [Fact]
    public async Task Down_restores_polish_day_names()
    {
        var id = await InsertOldScheduleAsync();
        await MigrateAsync(OurMigration);

        await MigrateAsync(MigrationBefore);

        await using var db = fx.CreateContext();
        var days = await db.Database
            .SqlQuery<string>($"""
                SELECT e->>'day' AS "Value"
                FROM schedules, jsonb_array_elements("Data"->'entries') WITH ORDINALITY AS t(e, ord)
                WHERE "Id" = {id}
                ORDER BY ord
                """)
            .ToListAsync();
        Assert.Equal(["Środa", "Poniedziałek"], days);
    }
}
