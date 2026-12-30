namespace degra_parser_api.Domain.Calendar;

/// <summary>
/// Calendar with every day of a semester, expanded from the file.
/// Final structure used in seeder and in the API.
/// </summary>
public class AcademicCalendar
{
    private AcademicCalendar(string semesterId, DateOnly startsOn, DateOnly endsOn, List<AcademicDayInfo> days)
    {
        SemesterId = semesterId;
        StartsOn = startsOn;
        EndsOn = endsOn;
        Days = days;
        _days = days.ToDictionary(d => d.Date);
    }

    public string SemesterId { get; }
    public DateOnly StartsOn { get; }
    public DateOnly EndsOn { get; }

    /// <summary> Every day in the calendar, indexed by date, so find is O(1) </summary>
    private readonly Dictionary<DateOnly, AcademicDayInfo> _days;

    /// <summary>Every day from StartsOn to EndsOn, sorted by date.</summary>
    public IReadOnlyList<AcademicDayInfo> Days { get; }

    /// <summary>Validates the file and expands it into days.</summary>
    public static AcademicCalendar FromFile(CalendarFile file)
    {
        var errors = CalendarValidator.Validate(file);
        if (errors.Count > 0)
            throw new ArgumentException($"Calendar '{file.Id}' is invalid: " + string.Join(", ", errors));

        var days = new List<AcademicDayInfo>();

        for (var d = file.StartsOn; d <= file.EndsOn; d = d.AddDays(1))
        {
            var week = file.Weeks.LastOrDefault(w => w.From <= d);
            var freeDay = file.FreeDays.FirstOrDefault(fd => fd.From <= d && d <= fd.To);

            if (week == null)
                throw new ArgumentException($"No week found for date {d:yyyy-MM-dd} in calendar '{file.Id}'.");

            AcademicDayInfo dayInfo;
            if (week.Type == "X")
                dayInfo = new AcademicDayInfo(d, DayKind.Free, null, freeDay?.Label);
            else if (freeDay != null)
                dayInfo = new AcademicDayInfo(d, DayKind.Free, null, freeDay.Label);
            else
                dayInfo = new AcademicDayInfo(d, DayKind.Classes, ToWeekType(week.Type), null);
            days.Add(dayInfo);
        }

        return new AcademicCalendar(file.Id, file.StartsOn, file.EndsOn, days);
    }
    
    /// <summary>The day, or null when the date is outside the semester.</summary>
    public AcademicDayInfo? Find(DateOnly date)
    {
        _days.TryGetValue(date, out var day);
        return day;
    }

    private static WeekType ToWeekType(string weekType)
    {
        return weekType switch
        {
            "I" => WeekType.I,
            "II" => WeekType.II,
            "I/II" => WeekType.Both,
            _ => throw new ArgumentException($"Unknown week type '{weekType}'.")
        };
    }


}
