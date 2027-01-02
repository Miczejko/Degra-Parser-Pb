using degra_parser_api.Controllers;
using degra_parser_api.Models;
using Microsoft.AspNetCore.Mvc;
using Xunit;
using Parsed = degra.parser.Schedule;

public class SchedulesControllerTests(PostgresFixture fx) : IClassFixture<PostgresFixture>
{
    private static Schedule NewSchedule(string title, DateTimeOffset syncedAt) => new()
    {
        Id = Guid.NewGuid(),
        Title = title,
        SyncedAt = syncedAt,
        SourceUrl = $"https://degra.test/{Guid.NewGuid():N}.pdf",
        Data = new Parsed(title, null, [], [], [], [])
    };

    [Fact]
    public async Task GetSchedule_returns_NotFound_for_unknown_id()
    {
        await using var db = fx.CreateContext();
        var controller = new SchedulesController(db);

        var result = await controller.GetSchedule(Guid.NewGuid(), CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Fact]
    public async Task GetSchedule_returns_the_requested_schedule()
    {
        var schedule = NewSchedule("Plan A", DateTimeOffset.UtcNow);
        await using (var seed = fx.CreateContext())
        {
            seed.Schedules.Add(schedule);
            await seed.SaveChangesAsync();
        }

        await using var db = fx.CreateContext();
        var result = await new SchedulesController(db).GetSchedule(schedule.Id, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<ScheduleDetailDto>(ok.Value);
        Assert.Equal(schedule.Id, dto.Id);
        Assert.Equal(schedule.SourceUrl, dto.SourceUrl);
        Assert.Equal("Plan A", dto.Data.Title);
    }

    private async Task<List<ScheduleSummaryDto>> GetAllAsync()
    {
        await using var db = fx.CreateContext();
        var result = await new SchedulesController(db).GetAll(CancellationToken.None);
        return Assert.IsType<List<ScheduleSummaryDto>>(Assert.IsType<OkObjectResult>(result.Result).Value);
    }

    [Fact]
    public async Task GetAll_returns_active_first_then_newest_first()
    {
        var older = NewSchedule("Starszy", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var newer = NewSchedule("Nowszy", new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));
        var inactive = NewSchedule("Nieaktywny", new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero));
        inactive.IsActive = false;
        await using (var seed = fx.CreateContext())
        {
            seed.Schedules.AddRange(inactive, older, newer);
            await seed.SaveChangesAsync();
        }

        Guid[] ours = [older.Id, newer.Id, inactive.Id];      // other tests share the database
        var list = (await GetAllAsync()).Where(s => ours.Contains(s.Id)).ToList();

        Assert.Equal([newer.Id, older.Id, inactive.Id], list.Select(s => s.Id));
        Assert.Equal([true, true, false], list.Select(s => s.IsActive));
    }

    [Fact]
    public async Task GetAll_returns_source_metadata_and_times()
    {
        var synced = new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
        var schedule = NewSchedule("Semestr V", synced);
        schedule.StudyMode = "stacjonarne";
        schedule.Program = "INF1";
        schedule.SemesterNumber = 5;
        schedule.CheckedAt = synced.AddDays(1);
        await using (var seed = fx.CreateContext())
        {
            seed.Schedules.Add(schedule);
            await seed.SaveChangesAsync();
        }

        Assert.Equal(
            new ScheduleSummaryDto(
                schedule.Id, "Semestr V", "stacjonarne", "INF1", 5, true, synced, synced.AddDays(1)),
            (await GetAllAsync()).Single(s => s.Id == schedule.Id));
    }

    // Discovery adds a row before the sync downloads the PDF (T1.6): there is nothing to show yet
    [Fact]
    public async Task Schedule_not_downloaded_yet_is_not_served()
    {
        var pending = NewSchedule("Semestr I", DateTimeOffset.UtcNow);
        pending.Data = null;
        await using (var seed = fx.CreateContext())
        {
            seed.Schedules.Add(pending);
            await seed.SaveChangesAsync();
        }

        Assert.DoesNotContain(await GetAllAsync(), s => s.Id == pending.Id);

        await using var db = fx.CreateContext();
        var result = await new SchedulesController(db).GetSchedule(pending.Id, CancellationToken.None);
        Assert.IsType<NotFoundResult>(result.Result);
    }
}
