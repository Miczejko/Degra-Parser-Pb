using degra_parser_api.Domain.Calendar;
using degra_parser_api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

/// <summary>
/// The migration that adds semesters / academic_days, checked on a database that already holds schedules
/// (DoD: empty DB is covered by PostgresFixture, which migrates every container from scratch).
/// Steps back to the migration before ours, so it has its own container (IClassFixture).
/// </summary>
public class AcademicCalendarMigrationTests(PostgresFixture fx) : IClassFixture<PostgresFixture>
{
    // The last migration before the calendar one. If a migration is added in between, update this.
    private const string MigrationBefore = "20261223143310_WeekPatternFromPart";

    private async Task MigrateAsync(string? target = null)
    {
        await using var db = fx.CreateContext();
        await db.Database.GetService<IMigrator>().MigrateAsync(target);
    }

    private async Task<bool> TableExistsAsync(string table)
    {
        await using var db = fx.CreateContext();
        return await db.Database
            .SqlQuery<bool>($"SELECT to_regclass({table}) IS NOT NULL AS \"Value\"")
            .SingleAsync();
    }

    [Fact]
    public async Task Migration_keeps_existing_schedules_and_adds_empty_calendar_tables()
    {
        await MigrateAsync(MigrationBefore);
        var id = Guid.NewGuid();
        await using (var db = fx.CreateContext())
        {
            // $$: single braces are JSON, double braces are parameters.
            await db.Database.ExecuteSqlAsync($$"""
                INSERT INTO schedules ("Id", "Title", "UpdatedAt", "Data", "SourceUrl", "ContentHash")
                VALUES ({{id}}, 'ISI 5', now(),
                        '{"title":"ISI 5","updatedAt":null,"timeSlots":[],"groups":[],"entries":[],"warnings":[]}'::jsonb,
                        {{$"https://example.com/{id}.pdf"}}, 'ABC123')
                """);
        }

        await MigrateAsync();

        await using var after = fx.CreateContext();
        Assert.Equal("ISI 5", (await after.Schedules.SingleAsync(s => s.Id == id)).Title);
        Assert.Equal(0, await after.Semesters.CountAsync());
        Assert.Equal(0, await after.AcademicDays.CountAsync());
    }

    [Fact]
    public async Task Down_removes_the_tables_and_up_works_again()
    {
        await MigrateAsync();
        await using (var db = fx.CreateContext())
        {
            var file = new CalendarFile("mig-test", new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 4),
                [new CalendarWeek(new DateOnly(2026, 10, 1), "I")], []);
            await new CalendarSeeder(db).SeedAsync(AcademicCalendar.FromFile(file), CancellationToken.None);
        }

        await MigrateAsync(MigrationBefore);
        Assert.False(await TableExistsAsync("academic_days"));
        Assert.False(await TableExistsAsync("semesters"));

        await MigrateAsync();
        Assert.True(await TableExistsAsync("academic_days"));
        Assert.True(await TableExistsAsync("semesters"));
    }
}
