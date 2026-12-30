namespace degra_parser_api.Domain.Calendar;

/// <summary>Checks a calendar file before it is used (T1.5, ADR-002: the validation catches transcription mistakes).</summary>
public static class CalendarValidator
{
    private static readonly string[] KnownWeekTypes = ["I", "II", "I/II", "X"];

    /// <summary>Returns every problem found; an empty list means the file is valid.</summary>
    public static IReadOnlyList<string> Validate(CalendarFile file)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(file.Id))
            errors.Add("Semester Id is empty or whitespace.");
        if (file.StartsOn > file.EndsOn)
            errors.Add("Semester Start Date is after End Date.");
        if (file.Weeks == null || file.Weeks.Count == 0){
            errors.Add("No weeks defined.");
            return errors;
        }

        if (file.Weeks[0].From != file.StartsOn)
            errors.Add($"First week {file.Weeks[0].From:yyyy-MM-dd} does not start on semester start date {file.StartsOn:yyyy-MM-dd}.");

        foreach(var week in file.Weeks)
        {
            if (!KnownWeekTypes.Contains(week.Type))
                errors.Add($"Week {week.From:yyyy-MM-dd} has unknown type '{week.Type}'.");
            if (week.From > file.EndsOn)
                errors.Add($"Week {week.From:yyyy-MM-dd} starts after semester end date {file.EndsOn:yyyy-MM-dd}.");
        }
        for (int i = 1; i < file.Weeks.Count; i++)
        {
            var week = file.Weeks[i];
            var previousWeek = file.Weeks[i - 1];
            if (week.From != MondayOf(previousWeek.From).AddDays(7))
                errors.Add($"Week {week.From:yyyy-MM-dd} does not start on the expected Monday after week {previousWeek.From:yyyy-MM-dd}.");
        }

        var sortedFreeDays = file.FreeDays.OrderBy(fd => fd.From).ToList();
        for (int i = 0; i < sortedFreeDays.Count; i++)
        {
            var freeDay = sortedFreeDays[i];
            if (freeDay.From > freeDay.To)
                errors.Add($"Free day range {freeDay.From:yyyy-MM-dd} to {freeDay.To:yyyy-MM-dd} has From date after To date.");
            if (freeDay.From < file.StartsOn || freeDay.To > file.EndsOn)
                errors.Add($"Free day range {freeDay.From:yyyy-MM-dd} to {freeDay.To:yyyy-MM-dd} is outside semester dates {file.StartsOn:yyyy-MM-dd} to {file.EndsOn:yyyy-MM-dd}.");
            if (i > 0 && freeDay.From <= sortedFreeDays[i - 1].To)
                errors.Add($"Free day range {freeDay.From:yyyy-MM-dd} to {freeDay.To:yyyy-MM-dd} overlaps with previous range {sortedFreeDays[i - 1].From:yyyy-MM-dd} to {sortedFreeDays[i - 1].To:yyyy-MM-dd}.");
        }

        return errors;
    }

    private static DateOnly MondayOf(DateOnly date) =>
        date.AddDays(-((int)date.DayOfWeek + 6) % 7);
}
