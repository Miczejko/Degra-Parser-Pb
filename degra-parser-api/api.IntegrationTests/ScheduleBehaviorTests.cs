using System.Text.Json;
using degra_parser_api.Data;
using degra_parser_api.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Parsed = degra.parser.Schedule;
using WeekPattern = degra.parser.WeekPattern;

public class ScheduleBehaviorTests(PostgresFixture fx) : IClassFixture<PostgresFixture>
{
    private static Parsed SampleData() => new(
        Title: "Plan 3A",
        UpdatedAt: "2026-11-22",
        TimeSlots: [new(1, "08:00", "08:45", [new("08:00", "08:45")])],
        Groups: [new("3A", "klasa", null, ["3A-1", "3A-2"])],
        Entries:
        [
            new(DayOfWeek.Monday, "08:00", "08:45", "Matematyka", "MAT", "wykład", "101", "Kowalski", "3A", WeekPattern.Every),
            new(DayOfWeek.Tuesday, "09:00", "09:45", "Fizyka", null, "lab", null, null, null, WeekPattern.WeekI)
        ],
        Warnings: ["ostrzeżenie"]);

    // Records with lists have no structural equality, so we compare JSON.
    private static string Json(Parsed s) => JsonSerializer.Serialize(s, JsonOpts.Default);

    private static Schedule NewSchedule(Guid? id = null) => new()
    {
        Id = id ?? Guid.NewGuid(),
        SourceUrl = $"https://degra.test/{Guid.NewGuid():N}.pdf",   // unique per row (unique index)
        Title = "Plan 3A",
        SyncedAt = new DateTimeOffset(2026, 11, 22, 12, 0, 0, TimeSpan.Zero),
        CheckedAt = new DateTimeOffset(2026, 11, 23, 12, 0, 0, TimeSpan.Zero),
        LastError = "HTTP 500",
        Data = SampleData()
    };

    [Fact]
    public async Task Data_roundtrips_through_jsonb()
    {
        var schedule = NewSchedule();
        await using (var db = fx.CreateContext())
        {
            db.Schedules.Add(schedule);
            await db.SaveChangesAsync();
        }

        await using var read = fx.CreateContext();
        var loaded = await read.Schedules.SingleAsync(s => s.Id == schedule.Id);

        Assert.Equal(Json(schedule.Data), Json(loaded.Data));
        Assert.Equal("Matematyka", loaded.Data.Entries[0].Subject);
        Assert.Null(loaded.Data.Entries[1].Room);
        Assert.Equal(WeekPattern.WeekI, loaded.Data.Entries[1].WeekPattern);
    }

    [Fact]
    public async Task Basic_fields_roundtrip()
    {
        var schedule = NewSchedule();
        await using (var db = fx.CreateContext())
        {
            db.Schedules.Add(schedule);
            await db.SaveChangesAsync();
        }

        await using var read = fx.CreateContext();
        var loaded = await read.Schedules.SingleAsync(s => s.Id == schedule.Id);

        Assert.Equal(schedule.Title, loaded.Title);
        Assert.Equal(schedule.SyncedAt, loaded.SyncedAt);
        Assert.Equal(schedule.CheckedAt, loaded.CheckedAt);
        Assert.Equal(schedule.LastError, loaded.LastError);
    }

    [Fact]
    public async Task Data_is_stored_as_camelCase_json()
    {
        var schedule = NewSchedule();
        await using var db = fx.CreateContext();
        db.Schedules.Add(schedule);
        await db.SaveChangesAsync();

        var hasKey = await db.Database
            .SqlQuery<bool>($"""SELECT "Data" ? 'timeSlots' AS "Value" FROM schedules WHERE "Id" = {schedule.Id}""")
            .SingleAsync();

        Assert.True(hasKey);
    }

    [Fact]
    public async Task Day_is_stored_as_english_name()
    {
        var schedule = NewSchedule();
        await using var db = fx.CreateContext();
        db.Schedules.Add(schedule);
        await db.SaveChangesAsync();

        var day = await db.Database
            .SqlQuery<string>($"""SELECT "Data"->'entries'->0->>'day' AS "Value" FROM schedules WHERE "Id" = {schedule.Id}""")
            .SingleAsync();

        Assert.Equal("Monday", day);
    }

    [Fact]
    public async Task Week_pattern_is_stored_as_name()
    {
        var schedule = NewSchedule();
        await using var db = fx.CreateContext();
        db.Schedules.Add(schedule);
        await db.SaveChangesAsync();

        var weeks = await db.Database
            .SqlQuery<string>($"""
                SELECT e->>'weekPattern' AS "Value"
                FROM schedules, jsonb_array_elements("Data"->'entries') WITH ORDINALITY AS t(e, ord)
                WHERE "Id" = {schedule.Id}
                ORDER BY ord
                """)
            .ToListAsync();

        Assert.Equal(["Every", "WeekI"], weeks);
    }

    [Fact]
    public async Task Duplicate_id_is_rejected()
    {
        var id = Guid.NewGuid();
        await using (var db = fx.CreateContext())
        {
            db.Schedules.Add(NewSchedule(id));
            await db.SaveChangesAsync();
        }

        await using var db2 = fx.CreateContext();
        db2.Schedules.Add(NewSchedule(id));
        await Assert.ThrowsAsync<DbUpdateException>(() => db2.SaveChangesAsync());
    }

    // A source found by discovery has a row before the sync downloads its PDF (T1.6)
    [Fact]
    public async Task Row_without_data_is_stored()
    {
        var schedule = NewSchedule();
        schedule.Data = null;
        await using (var db = fx.CreateContext())
        {
            db.Schedules.Add(schedule);
            await db.SaveChangesAsync();
        }

        await using var read = fx.CreateContext();
        Assert.Null((await read.Schedules.SingleAsync(s => s.Id == schedule.Id)).Data);
    }

    [Fact]
    public async Task Replacing_data_is_persisted()
    {
        var schedule = NewSchedule();
        await using (var db = fx.CreateContext())
        {
            db.Schedules.Add(schedule);
            await db.SaveChangesAsync();
        }

        await using (var db = fx.CreateContext())
        {
            var loaded = await db.Schedules.SingleAsync(s => s.Id == schedule.Id);
            loaded.Title = "Zmieniony";
            loaded.Data = SampleData() with { Title = "Nowe dane" };
            await db.SaveChangesAsync();
        }

        await using var read = fx.CreateContext();
        var result = await read.Schedules.SingleAsync(s => s.Id == schedule.Id);
        Assert.Equal("Zmieniony", result.Title);
        Assert.Equal("Nowe dane", result.Data.Title);
    }

    [Fact]
    public async Task Deleting_removes_row()
    {
        var schedule = NewSchedule();
        await using (var db = fx.CreateContext())
        {
            db.Schedules.Add(schedule);
            await db.SaveChangesAsync();
        }

        await using (var db = fx.CreateContext())
        {
            var loaded = await db.Schedules.SingleAsync(s => s.Id == schedule.Id);
            db.Schedules.Remove(loaded);
            await db.SaveChangesAsync();
        }

        await using var read = fx.CreateContext();
        Assert.False(await read.Schedules.AnyAsync(s => s.Id == schedule.Id));
    }
}
