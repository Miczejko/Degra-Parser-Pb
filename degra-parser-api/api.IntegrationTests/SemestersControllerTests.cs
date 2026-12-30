using degra_parser_api.Controllers;
using degra_parser_api.Domain.Calendar;
using degra_parser_api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Time.Testing;
using Xunit;

/// <summary>
/// GET /api/semesters/current (FR-CAL-05). "Today" comes from TimeProvider and is the date in Europe/Warsaw
/// (ADR-013), not the UTC date: around midnight the two differ by a day.
/// </summary>
public class SemestersControllerTests(PostgresFixture fx) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    // Two short semesters a year apart. 2026: Thu 1.10 – Wed 14.10. 2027: Fri 1.10 – Sun 3.10.
    private static readonly CalendarFile Autumn2026 = new(
        "test-2026", new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 14),
        [
            new CalendarWeek(new DateOnly(2026, 10, 1), "I"),
            new CalendarWeek(new DateOnly(2026, 10, 5), "II"),
            new CalendarWeek(new DateOnly(2026, 10, 12), "I/II"),
        ],
        [new FreeDayRange(new DateOnly(2026, 10, 7), new DateOnly(2026, 10, 7), "Dzień rektorski")]);

    private static readonly CalendarFile Autumn2027 = new(
        "test-2027", new DateOnly(2027, 10, 1), new DateOnly(2027, 10, 3),
        [new CalendarWeek(new DateOnly(2027, 10, 1), "X")], []);

    public async Task InitializeAsync()
    {
        foreach (var file in new[] { Autumn2026, Autumn2027 })
        {
            await using var db = fx.CreateContext();
            await new CalendarSeeder(db).SeedAsync(AcademicCalendar.FromFile(file), CancellationToken.None);
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<ActionResult<SemesterDto>> GetCurrentAtAsync(string utcInstant)
    {
        var time = new FakeTimeProvider(DateTimeOffset.Parse(utcInstant));
        await using var db = fx.CreateContext();
        return await new SemestersController(db, time).GetCurrent(CancellationToken.None);
    }

    [Fact]
    public async Task Returns_the_semester_that_contains_today_with_all_its_days()
    {
        var result = await GetCurrentAtAsync("2026-10-07T10:00:00Z");

        var dto = Assert.IsType<SemesterDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal("test-2026", dto.Id);
        Assert.Equal(new DateOnly(2026, 10, 1), dto.StartsOn);
        Assert.Equal(new DateOnly(2026, 10, 14), dto.EndsOn);
        Assert.Equal(14, dto.Days.Count);
        Assert.Equal(dto.Days.Select(d => d.Date).Order(), dto.Days.Select(d => d.Date)); // sorted by date
    }

    [Fact]
    public async Task Days_use_the_same_codes_as_the_database()
    {
        var result = await GetCurrentAtAsync("2026-10-07T10:00:00Z");

        var days = Assert.IsType<SemesterDto>(Assert.IsType<OkObjectResult>(result.Result).Value).Days;
        Assert.Equal(new AcademicDayDto(new DateOnly(2026, 10, 1), "Classes", "I", null), days[0]);
        Assert.Equal(new AcademicDayDto(new DateOnly(2026, 10, 5), "Classes", "II", null), days[4]);
        Assert.Equal(new AcademicDayDto(new DateOnly(2026, 10, 7), "Free", null, "Dzień rektorski"), days[6]);
        Assert.Equal(new AcademicDayDto(new DateOnly(2026, 10, 12), "Classes", "Both", null), days[11]);
    }

    [Fact]
    public async Task Picks_the_right_semester_when_there_are_several()
    {
        var result = await GetCurrentAtAsync("2027-10-02T10:00:00Z");

        var dto = Assert.IsType<SemesterDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal("test-2027", dto.Id);
        Assert.All(dto.Days, d => Assert.Equal("Free", d.Kind)); // week X
    }

    [Theory]
    [InlineData("2026-09-15T10:00:00Z")] // before the first semester
    [InlineData("2027-03-01T10:00:00Z")] // between semesters
    public async Task Returns_NotFound_when_no_semester_contains_today(string utcInstant)
    {
        var result = await GetCurrentAtAsync(utcInstant);

        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Fact]
    public async Task Today_is_the_date_in_Warsaw_not_in_UTC_at_the_start()
    {
        // 30.09 22:30 UTC = 1.10 00:30 in Warsaw (CEST, +2): the semester has already started.
        var result = await GetCurrentAtAsync("2026-09-30T22:30:00Z");

        Assert.IsType<OkObjectResult>(result.Result);
    }

    [Fact]
    public async Task Today_is_the_date_in_Warsaw_not_in_UTC_at_the_end()
    {
        // 14.10 22:30 UTC = 15.10 00:30 in Warsaw: the semester ended on 14.10.
        var result = await GetCurrentAtAsync("2026-10-14T22:30:00Z");

        Assert.IsType<NotFoundResult>(result.Result);
    }
}
