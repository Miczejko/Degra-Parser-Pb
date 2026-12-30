using System.Text.Json;
using degra_parser_api.Domain.Calendar;
using degra_parser_api.Services;

namespace api.UnitTests;

public class AcademicCalendarTests
{
    // A small semester, three weeks long, with every week type and one free-day range:
    //   Thu 1.10 – Sun 4.10   I      (first week starts mid-week, on startsOn)
    //   Mon 5.10 – Sun 11.10  II     (7–8.10 free, "Dzień wolny")
    //   Mon 12.10 – Sun 18.10 X      (whole week free)
    //   Mon 19.10 – Wed 21.10 I/II   (last week ends on endsOn)
    private static readonly CalendarFile Sample = new(
        "test-zima",
        new DateOnly(2026, 10, 1),
        new DateOnly(2026, 10, 21),
        [
            new CalendarWeek(new DateOnly(2026, 10, 1), "I"),
            new CalendarWeek(new DateOnly(2026, 10, 5), "II"),
            new CalendarWeek(new DateOnly(2026, 10, 12), "X"),
            new CalendarWeek(new DateOnly(2026, 10, 19), "I/II"),
        ],
        [
            new FreeDayRange(new DateOnly(2026, 10, 7), new DateOnly(2026, 10, 8), "Dzień wolny"),
        ]);

    private static DateOnly D(int month, int day) => new(2026, month, day);

    // ---------------------------------------------------------------- validation: valid files

    [Fact]
    public void Sample_file_is_valid()
    {
        Assert.Empty(CalendarValidator.Validate(Sample));
    }

    [Fact]
    public void Free_days_may_overlap_weeks_including_week_X()
    {
        var file = Sample with { FreeDays = [new FreeDayRange(D(10, 10), D(10, 14), null)] };

        Assert.Empty(CalendarValidator.Validate(file));
    }

    [Fact]
    public void Free_days_are_optional()
    {
        Assert.Empty(CalendarValidator.Validate(Sample with { FreeDays = [] }));
    }

    // ---------------------------------------------------------------- validation: invalid files

    public static TheoryData<string, CalendarFile> InvalidFiles => new()
    {
        { "empty id", Sample with { Id = " " } },
        { "ends before it starts", Sample with { EndsOn = D(9, 30) } },
        { "no weeks", Sample with { Weeks = [] } },
        {
            "first week does not start on startsOn",
            Sample with { Weeks = [new(D(10, 2), "I"), .. Sample.Weeks.Skip(1)] }
        },
        {
            "week does not start on Monday",
            Sample with { Weeks = [Sample.Weeks[0], new(D(10, 6), "II"), .. Sample.Weeks.Skip(2)] }
        },
        {
            "missing week (gap of 14 days)",
            Sample with { Weeks = [Sample.Weeks[0], Sample.Weeks[1], Sample.Weeks[3]] }
        },
        {
            "weeks out of order",
            Sample with { Weeks = [Sample.Weeks[0], Sample.Weeks[2], Sample.Weeks[1], Sample.Weeks[3]] }
        },
        {
            "same week twice",
            Sample with { Weeks = [.. Sample.Weeks.Take(2), Sample.Weeks[1], .. Sample.Weeks.Skip(2)] }
        },
        {
            "unknown week type",
            Sample with { Weeks = [Sample.Weeks[0], new(D(10, 5), "III"), .. Sample.Weeks.Skip(2)] }
        },
        {
            "week starts after endsOn",
            Sample with { Weeks = [.. Sample.Weeks, new(D(10, 26), "I")] }
        },
        {
            "free days end before they start",
            Sample with { FreeDays = [new(D(10, 8), D(10, 7), null)] }
        },
        {
            "free days before the semester",
            Sample with { FreeDays = [new(D(9, 28), D(10, 2), null)] }
        },
        {
            "free days after the semester",
            Sample with { FreeDays = [new(D(10, 20), D(10, 23), null)] }
        },
        {
            "free day ranges overlap each other",
            Sample with { FreeDays = [new(D(10, 6), D(10, 8), null), new(D(10, 8), D(10, 9), null)] }
        },
    };

    [Theory]
    [MemberData(nameof(InvalidFiles))]
    public void Invalid_file_is_reported(string problem, CalendarFile file)
    {
        var errors = CalendarValidator.Validate(file);

        Assert.True(errors.Count > 0, $"Expected a validation error for: {problem}");
    }

    [Fact]
    public void Building_a_calendar_from_an_invalid_file_throws()
    {
        Assert.Throws<ArgumentException>(() => AcademicCalendar.FromFile(Sample with { Weeks = [] }));
    }

    // ---------------------------------------------------------------- expansion into days

    [Fact]
    public void Every_day_of_the_semester_gets_exactly_one_entry()
    {
        var calendar = AcademicCalendar.FromFile(Sample);

        Assert.Equal(21, calendar.Days.Count);
        Assert.Equal(D(10, 1), calendar.Days[0].Date);
        Assert.Equal(D(10, 21), calendar.Days[^1].Date);
        Assert.Equal(calendar.Days.Select(d => d.Date).Order(), calendar.Days.Select(d => d.Date)); // sorted
    }

    [Theory]
    [InlineData(10, 1, WeekType.I)]    // first day, the week starts on a Thursday
    [InlineData(10, 4, WeekType.I)]    // Sunday: weekends follow the week type
    [InlineData(10, 5, WeekType.II)]   // first Monday of the next week
    [InlineData(10, 9, WeekType.II)]   // after the free days, same week
    [InlineData(10, 19, WeekType.Both)] // I/II is stored as Both (Q-14)
    [InlineData(10, 21, WeekType.Both)] // last day: the last week ends on endsOn
    public void Class_days_get_the_type_of_their_week(int month, int day, WeekType expected)
    {
        var info = AcademicCalendar.FromFile(Sample).Find(D(month, day));

        Assert.NotNull(info);
        Assert.Equal(DayKind.Classes, info.Kind);
        Assert.Equal<WeekType?>(expected, info.WeekType);
        Assert.Null(info.Label);
    }

    [Theory]
    [InlineData(10, 7)]
    [InlineData(10, 8)] // "to" is inclusive
    public void Free_days_are_free_with_their_label_and_no_week_type(int month, int day)
    {
        var info = AcademicCalendar.FromFile(Sample).Find(D(month, day));

        Assert.NotNull(info);
        Assert.Equal(DayKind.Free, info.Kind);
        Assert.Null(info.WeekType);
        Assert.Equal("Dzień wolny", info.Label);
    }

    [Theory]
    [InlineData(10, 12)]
    [InlineData(10, 15)]
    [InlineData(10, 18)]
    public void Every_day_of_week_X_is_free(int month, int day)
    {
        var info = AcademicCalendar.FromFile(Sample).Find(D(month, day));

        Assert.NotNull(info);
        Assert.Equal(DayKind.Free, info.Kind);
        Assert.Null(info.WeekType);
    }

    [Fact]
    public void Free_day_inside_week_X_keeps_its_label()
    {
        var file = Sample with { FreeDays = [new FreeDayRange(D(10, 14), D(10, 14), "Święto")] };

        var info = AcademicCalendar.FromFile(file).Find(D(10, 14));

        Assert.Equal(DayKind.Free, info!.Kind);
        Assert.Equal("Święto", info.Label);
    }

    [Theory]
    [InlineData(9, 30)]
    [InlineData(10, 22)]
    public void Day_outside_the_semester_is_not_found(int month, int day)
    {
        Assert.Null(AcademicCalendar.FromFile(Sample).Find(D(month, day)));
    }

    [Fact]
    public void Calendar_keeps_semester_id_and_range()
    {
        var calendar = AcademicCalendar.FromFile(Sample);

        Assert.Equal("test-zima", calendar.SemesterId);
        Assert.Equal(D(10, 1), calendar.StartsOn);
        Assert.Equal(D(10, 21), calendar.EndsOn);
    }

    // ---------------------------------------------------------------- reading the JSON file

    [Fact]
    public void Json_in_the_documented_format_is_read()
    {
        const string json = """
            {
              "id": "test-zima",
              "startsOn": "2026-10-01",
              "endsOn": "2026-10-21",
              "weeks": [
                { "from": "2026-10-01", "type": "I" },
                { "from": "2026-10-05", "type": "II" },
                { "from": "2026-10-12", "type": "X" },
                { "from": "2026-10-19", "type": "I/II" }
              ],
              "freeDays": [ { "from": "2026-10-07", "to": "2026-10-08", "label": "Dzień wolny" } ]
            }
            """;

        var file = CalendarFileReader.Parse(json);

        Assert.Equal(Sample.Id, file.Id);
        Assert.Equal(Sample.StartsOn, file.StartsOn);
        Assert.Equal(Sample.EndsOn, file.EndsOn);
        Assert.Equal(Sample.Weeks, file.Weeks);
        Assert.Equal(Sample.FreeDays, file.FreeDays);
    }

    [Fact]
    public void Free_day_label_is_optional_in_json()
    {
        const string json = """
            { "id": "x", "startsOn": "2026-10-01", "endsOn": "2026-10-04",
              "weeks": [ { "from": "2026-10-01", "type": "I" } ],
              "freeDays": [ { "from": "2026-10-02", "to": "2026-10-02" } ] }
            """;

        Assert.Null(CalendarFileReader.Parse(json).FreeDays[0].Label);
    }

    [Fact]
    public void Unknown_property_in_json_is_rejected()
    {
        // A typo in a field name must not be silently ignored.
        const string json = """
            { "id": "x", "startsOn": "2026-10-01", "endsOn": "2026-10-04",
              "weeks": [ { "from": "2026-10-01", "tpye": "I" } ], "freeDays": [] }
            """;

        Assert.ThrowsAny<JsonException>(() => CalendarFileReader.Parse(json));
    }

    // ---------------------------------------------------------------- the real calendar file(s)

    private static string CalendarDirectory => Path.Combine(AppContext.BaseDirectory, "Calendar");

    public static TheoryData<string> CalendarFiles
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (var path in Directory.GetFiles(CalendarDirectory, "*.json"))
                data.Add(Path.GetFileName(path));
            return data;
        }
    }

    // Runs for every file in Calendar/: a new semester file that is invalid fails CI (procedure "nowy semestr").
    [Theory]
    [MemberData(nameof(CalendarFiles))]
    public void Calendar_file_in_repository_is_valid(string fileName)
    {
        var file = CalendarFileReader.Parse(File.ReadAllText(Path.Combine(CalendarDirectory, fileName)));

        Assert.Empty(CalendarValidator.Validate(file));
        Assert.Equal(Path.GetFileNameWithoutExtension(fileName), file.Id); // file name = semester id
    }

    [Fact]
    public void LoadAll_reads_every_file_in_the_directory()
    {
        var calendars = CalendarFileReader.LoadAll(CalendarDirectory);

        Assert.Contains(calendars, c => c.SemesterId == "2026-zima");
    }

    [Fact]
    public void LoadAll_rejects_semesters_that_overlap()
    {
        // A day belongs to one semester only (date is the primary key of academic_days).
        var dir = Directory.CreateTempSubdirectory("calendar-test-").FullName;
        try
        {
            var a = """
                { "id": "a", "startsOn": "2026-10-01", "endsOn": "2026-10-11",
                  "weeks": [ { "from": "2026-10-01", "type": "I" }, { "from": "2026-10-05", "type": "II" } ],
                  "freeDays": [] }
                """;
            var b = """
                { "id": "b", "startsOn": "2026-10-05", "endsOn": "2026-10-11",
                  "weeks": [ { "from": "2026-10-05", "type": "I" } ], "freeDays": [] }
                """;
            File.WriteAllText(Path.Combine(dir, "a.json"), a);
            File.WriteAllText(Path.Combine(dir, "b.json"), b);

            Assert.Throws<ArgumentException>(() => CalendarFileReader.LoadAll(dir));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // Spot checks against the image parser/degra.parser/testData/calendar/2026-zima.png.
    [Theory]
    [InlineData("2026-10-01", DayKind.Classes, WeekType.I)]      // first day, Thursday
    [InlineData("2026-10-05", DayKind.Classes, WeekType.II)]
    [InlineData("2026-11-10", DayKind.Free, null)]               // 9–11.11 free
    [InlineData("2026-11-11", DayKind.Free, null)]
    [InlineData("2026-11-12", DayKind.Classes, WeekType.I)]
    [InlineData("2026-12-23", DayKind.Classes, WeekType.I)]      // last day before the break
    [InlineData("2026-12-24", DayKind.Free, null)]               // Christmas break
    [InlineData("2026-12-30", DayKind.Free, null)]               // week X
    [InlineData("2027-01-08", DayKind.Free, null)]               // week X, last day of the break
    [InlineData("2027-01-11", DayKind.Classes, WeekType.II)]     // after two X weeks: II
    [InlineData("2027-01-27", DayKind.Classes, WeekType.Both)]   // week I/II
    [InlineData("2027-02-01", DayKind.Classes, WeekType.I)]      // after I/II: I again
    [InlineData("2027-02-03", DayKind.Classes, WeekType.I)]      // last day of the semester
    public void Winter_2026_matches_the_university_calendar(string date, DayKind kind, WeekType? weekType)
    {
        var calendar = CalendarFileReader.LoadAll(CalendarDirectory).Single(c => c.SemesterId == "2026-zima");

        var info = calendar.Find(DateOnly.Parse(date));

        Assert.NotNull(info);
        Assert.Equal(kind, info.Kind);
        Assert.Equal(weekType, info.WeekType);
    }
}
