using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

/// <summary>
/// The migration that adds source metadata to schedules (T1.6), on a database that already holds schedules.
/// Steps back to the migration before ours, so it has its own container (IClassFixture).
/// </summary>
public class ScheduleSourceMetadataMigrationTests(PostgresFixture fx) : IClassFixture<PostgresFixture>
{
    // The last migration before ours. If a migration is added in between, update this.
    private const string MigrationBefore = "20261230105020_AddAcademicCalendar";
    private const string OurMigration = "20261230164727_AddScheduleSourceMetadata";

    private const string EmptyData =
        """{"title":"ISI 5","updatedAt":null,"timeSlots":[],"groups":[],"entries":[],"warnings":[]}""";

    private async Task MigrateAsync(string? target = null)
    {
        await using var db = fx.CreateContext();
        await db.Database.GetService<IMigrator>().MigrateAsync(target);
    }

    private async Task InsertOldRowAsync(Guid id)
    {
        await using var db = fx.CreateContext();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO schedules ("Id", "Title", "UpdatedAt", "Data", "SourceUrl", "ContentHash")
            VALUES ({id}, 'ISI 5', now(), {EmptyData}::jsonb, {$"https://example.com/{id}.pdf"}, 'ABC123')
            """);
    }

    [Fact]
    public async Task Existing_schedules_stay_active_with_their_data()
    {
        await MigrateAsync(MigrationBefore);
        var id = Guid.NewGuid();
        await InsertOldRowAsync(id);

        await MigrateAsync();

        await using var db = fx.CreateContext();
        var row = await db.Schedules.SingleAsync(s => s.Id == id);
        Assert.True(row.IsActive);
        Assert.Equal(("", "", 0), (row.StudyMode, row.Program, row.SemesterNumber));
        Assert.Equal("ISI 5", row.Data!.Title);
        Assert.Equal("ABC123", row.ContentHash);
    }

    [Fact]
    public async Task Duplicate_urls_keep_only_the_newest_row()
    {
        await MigrateAsync(MigrationBefore);
        var (older, newer) = (Guid.NewGuid(), Guid.NewGuid());
        var url = $"https://example.com/{Guid.NewGuid():N}.pdf";
        await using (var db = fx.CreateContext())
        {
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO schedules ("Id", "Title", "UpdatedAt", "Data", "SourceUrl", "ContentHash")
                VALUES ({older}, 'Stary', now() - interval '1 day', {EmptyData}::jsonb, {url}, 'A'),
                       ({newer}, 'Nowy',  now(),                    {EmptyData}::jsonb, {url}, 'B')
                """);
        }

        await MigrateAsync();

        await using var after = fx.CreateContext();
        var row = Assert.Single(await after.Schedules.Where(s => s.SourceUrl == url).ToListAsync());
        Assert.Equal(newer, row.Id);
    }

    [Fact]
    public async Task Down_drops_rows_without_data_and_keeps_the_others_then_up_works_again()
    {
        await MigrateAsync(OurMigration);    // not the latest: the rows below use the columns of that time
        var withData = Guid.NewGuid();
        var withoutData = Guid.NewGuid();
        await InsertOldRowAsync(withData);
        await using (var db = fx.CreateContext())
        {
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO schedules ("Id", "Title", "UpdatedAt", "Data", "SourceUrl", "ContentHash")
                VALUES ({withoutData}, 'Semestr I', now(), NULL, {$"https://example.com/{withoutData}.pdf"}, '')
                """);
        }

        await MigrateAsync(MigrationBefore);

        await using (var db = fx.CreateContext())
        {
            var ids = await db.Database
                .SqlQuery<Guid>($"""SELECT "Id" AS "Value" FROM schedules""")
                .ToListAsync();
            Assert.Contains(withData, ids);
            Assert.DoesNotContain(withoutData, ids);
        }

        await MigrateAsync();
        await using var after = fx.CreateContext();
        Assert.True((await after.Schedules.SingleAsync(s => s.Id == withData)).IsActive);
    }
}
