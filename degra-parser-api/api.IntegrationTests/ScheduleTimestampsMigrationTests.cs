using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

/// <summary>
/// The migration that splits UpdatedAt into SyncedAt, CheckedAt and LastError (T1.7), on a database that already
/// holds schedules. Moves the schema back and forth, so it has its own container (IClassFixture).
/// </summary>
public class ScheduleTimestampsMigrationTests(PostgresFixture fx) : IClassFixture<PostgresFixture>
{
    // The last migration before ours. If a migration is added in between, update this.
    private const string MigrationBefore = "20261230164727_AddScheduleSourceMetadata";

    private const string EmptyData =
        """{"title":"ISI 5","updatedAt":null,"timeSlots":[],"groups":[],"entries":[],"warnings":[]}""";

    private static readonly DateTimeOffset Updated = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    private async Task MigrateAsync(string? target = null)
    {
        await using var db = fx.CreateContext();
        await db.Database.GetService<IMigrator>().MigrateAsync(target);
    }

    private async Task<Guid> InsertOldRowAsync(string? data)
    {
        var id = Guid.NewGuid();
        await using var db = fx.CreateContext();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO schedules ("Id", "Title", "UpdatedAt", "Data", "SourceUrl", "ContentHash")
            VALUES ({id}, 'ISI 5', {Updated}, {data}::jsonb, {$"https://example.com/{id}.pdf"}, 'ABC123')
            """);
        return id;
    }

    [Fact]
    public async Task UpdatedAt_is_kept_as_SyncedAt_only_for_downloaded_schedules()
    {
        await MigrateAsync(MigrationBefore);
        var downloaded = await InsertOldRowAsync(EmptyData);
        var pending = await InsertOldRowAsync(null);

        await MigrateAsync();

        await using var db = fx.CreateContext();
        var row = await db.Schedules.SingleAsync(s => s.Id == downloaded);
        Assert.Equal(Updated, row.SyncedAt);
        Assert.Null(row.CheckedAt);
        Assert.Null(row.LastError);
        Assert.Equal("ISI 5", row.Data!.Title);
        Assert.Equal("ABC123", row.ContentHash);
        Assert.Null((await db.Schedules.SingleAsync(s => s.Id == pending)).SyncedAt);
    }

    [Fact]
    public async Task Down_restores_UpdatedAt_and_up_works_again()
    {
        await MigrateAsync(MigrationBefore);
        var downloaded = await InsertOldRowAsync(EmptyData);
        var pending = await InsertOldRowAsync(null);
        await MigrateAsync();

        await MigrateAsync(MigrationBefore);

        await using (var db = fx.CreateContext())
        {
            var restored = await db.Database
                .SqlQuery<DateTimeOffset>($"""SELECT "UpdatedAt" AS "Value" FROM schedules WHERE "Id" = {downloaded}""")
                .SingleAsync();
            Assert.Equal(Updated, restored);
            Assert.Equal(1, await db.Database
                .SqlQuery<int>($"""SELECT count(*)::int AS "Value" FROM schedules WHERE "Id" = {pending}""")
                .SingleAsync());
        }

        await MigrateAsync();
        await using var after = fx.CreateContext();
        Assert.Equal(Updated, (await after.Schedules.SingleAsync(s => s.Id == downloaded)).SyncedAt);
    }
}
