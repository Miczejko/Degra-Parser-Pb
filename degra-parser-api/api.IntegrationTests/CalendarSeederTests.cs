using degra_parser_api.Domain.Calendar;
using degra_parser_api.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

/// <summary>
/// CalendarSeeder writes an AcademicCalendar into semesters / academic_days. It runs on every start,
/// so running it again must give the same state (FR-CAL-02: idempotent), and a corrected file must win.
/// The date is the primary key of academic_days, so two semesters can never share a day: every test uses
/// its own semester id and its own dates (shifted by whole 52-week blocks, which keeps the weekdays).
/// </summary>
public class CalendarSeederTests(PostgresFixture fx) : IClassFixture<PostgresFixture>
{
    // Day of the sample semester, moved `shift` × 364 days forward (Thursday stays Thursday).
    private static DateOnly D(int shift, int month, int day) => new DateOnly(2026, month, day).AddDays(364 * shift);

    // Thu 1.10 – Wed 14.10 (shifted): week II, week I (with 7.10 free), then week I/II.
    private static CalendarFile File(string id, int shift) => new(
        id, D(shift, 10, 1), D(shift, 10, 14),
        [
            new CalendarWeek(D(shift, 10, 1), "II"),
            new CalendarWeek(D(shift, 10, 5), "I"),
            new CalendarWeek(D(shift, 10, 12), "I/II"),
        ],
        [new FreeDayRange(D(shift, 10, 7), D(shift, 10, 7), "Dzień rektorski")]);

    private async Task SeedAsync(CalendarFile file)
    {
        await using var db = fx.CreateContext();
        await new CalendarSeeder(db).SeedAsync(AcademicCalendar.FromFile(file), CancellationToken.None);
    }

    private async Task<List<(DateOnly Date, DayKind Kind, WeekType? WeekType, string? Label)>> DaysAsync(string id)
    {
        await using var db = fx.CreateContext();
        var days = await db.AcademicDays
            .Where(d => d.SemesterId == id)
            .OrderBy(d => d.Date)
            .ToListAsync();
        return days.Select(d => (d.Date, d.Kind, d.WeekType, d.Label)).ToList();
    }

    [Fact]
    public async Task Seed_writes_the_semester_and_one_row_per_day()
    {
        await SeedAsync(File("seed-basic", 1));

        await using var db = fx.CreateContext();
        var semester = await db.Semesters.SingleAsync(s => s.Id == "seed-basic");
        Assert.Equal(D(1, 10, 1), semester.StartsOn);
        Assert.Equal(D(1, 10, 14), semester.EndsOn);

        var days = await DaysAsync("seed-basic");
        Assert.Equal(14, days.Count);
        Assert.Equal((D(1, 10, 1), DayKind.Classes, (WeekType?)WeekType.II, (string?)null), days[0]);
        Assert.Equal((D(1, 10, 7), DayKind.Free, (WeekType?)null, (string?)"Dzień rektorski"), days[6]);
        Assert.Equal((D(1, 10, 12), DayKind.Classes, (WeekType?)WeekType.Both, (string?)null), days[11]);
    }

    [Fact]
    public async Task Seeding_twice_gives_the_same_state()
    {
        await SeedAsync(File("seed-twice", 2));
        var first = await DaysAsync("seed-twice");

        await SeedAsync(File("seed-twice", 2));
        var second = await DaysAsync("seed-twice");

        Assert.Equal(first, second);
        await using var db = fx.CreateContext();
        Assert.Equal(1, await db.Semesters.CountAsync(s => s.Id == "seed-twice"));
    }

    [Fact]
    public async Task Corrected_file_updates_existing_rows()
    {
        await SeedAsync(File("seed-fix", 3));

        // Week types were transcribed the wrong way round, and 8.10 is free too.
        var corrected = File("seed-fix", 3) with
        {
            Weeks =
            [
                new CalendarWeek(D(3, 10, 1), "I"),
                new CalendarWeek(D(3, 10, 5), "II"),
                new CalendarWeek(D(3, 10, 12), "I/II"),
            ],
            FreeDays = [new FreeDayRange(D(3, 10, 7), D(3, 10, 8), "Dni rektorskie")],
        };
        await SeedAsync(corrected);

        var days = await DaysAsync("seed-fix");
        Assert.Equal(14, days.Count);
        Assert.Equal(WeekType.I, days[0].WeekType);    // 1.10
        Assert.Equal(WeekType.II, days[4].WeekType);   // 5.10
        Assert.Equal("Dni rektorskie", days[6].Label); // 7.10, label changed
        Assert.Equal(DayKind.Free, days[7].Kind);      // 8.10, newly free
        Assert.Null(days[7].WeekType);
    }

    [Fact]
    public async Task Shortened_semester_removes_days_that_no_longer_belong_to_it()
    {
        await SeedAsync(File("seed-short", 4));

        var shorter = File("seed-short", 4) with
        {
            EndsOn = D(4, 10, 11),
            Weeks = [new CalendarWeek(D(4, 10, 1), "II"), new CalendarWeek(D(4, 10, 5), "I")],
        };
        await SeedAsync(shorter);

        var days = await DaysAsync("seed-short");
        Assert.Equal(11, days.Count);
        Assert.Equal(D(4, 10, 11), days[^1].Date);

        await using var db = fx.CreateContext();
        Assert.Equal(D(4, 10, 11), (await db.Semesters.SingleAsync(s => s.Id == "seed-short")).EndsOn);
        Assert.False(await db.AcademicDays.AnyAsync(d => d.Date > D(4, 10, 11) && d.Date <= D(4, 10, 14)));
    }

    [Fact]
    public async Task Seeding_one_semester_does_not_touch_another()
    {
        await SeedAsync(File("seed-other", 5));
        var before = await DaysAsync("seed-other");

        await SeedAsync(File("seed-neighbour", 6));
        await SeedAsync(File("seed-neighbour", 6));

        Assert.Equal(before, await DaysAsync("seed-other"));
        Assert.Equal(14, (await DaysAsync("seed-neighbour")).Count);
    }
}
