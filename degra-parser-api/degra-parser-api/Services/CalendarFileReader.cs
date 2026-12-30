using System.Text.Json;
using System.Text.Json.Serialization;

using degra_parser_api.Domain.Calendar;

namespace degra_parser_api.Services;

/// <summary>Reads calendar files from disk. Runs at startup; an invalid file stops the application.</summary>
public static class CalendarFileReader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        // JSON uses camelCase ("startsOn"), the C# records PascalCase (StartsOn).
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        // A typo in a field name ("tpye") must fail instead of being silently ignored.
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    /// <summary>Parses one file. Throws <see cref="JsonException"/> on malformed JSON or an unknown property.</summary>
    public static CalendarFile Parse(string json) =>
        JsonSerializer.Deserialize<CalendarFile>(json, Options)
        ?? throw new JsonException("Calendar file is empty (the JSON is 'null').");

    /// <summary>
    /// Reads every *.json in the directory and expands it (AcademicCalendar.FromFile validates each one).
    /// Throws <see cref="ArgumentException"/> when two semesters share an id or overlap in dates:
    /// a day can belong to one semester only (date is the primary key of academic_days).
    /// </summary>
    public static IReadOnlyList<AcademicCalendar> LoadAll(string directory)
    {
        var calendars = Directory.GetFiles(directory, "*.json")
            .Order(StringComparer.Ordinal)                 // stable order, whatever the file system returns
            .Select(Load)
            .OrderBy(c => c.StartsOn)
            .ToList();

        var duplicate = calendars.GroupBy(c => c.SemesterId).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
            throw new ArgumentException($"Semester '{duplicate.Key}' is defined in more than one calendar file.");

        // Sorted by start date, so it is enough to compare each semester with the one before it.
        for (var i = 1; i < calendars.Count; i++)
        {
            var previous = calendars[i - 1];
            var current = calendars[i];
            if (current.StartsOn <= previous.EndsOn)
                throw new ArgumentException(
                    $"Semesters '{previous.SemesterId}' ({previous.StartsOn:yyyy-MM-dd}..{previous.EndsOn:yyyy-MM-dd}) " +
                    $"and '{current.SemesterId}' ({current.StartsOn:yyyy-MM-dd}..{current.EndsOn:yyyy-MM-dd}) overlap.");
        }

        return calendars;
    }

    // One file → validated calendar. The file name is added to JSON errors, so a broken file is easy to find.
    private static AcademicCalendar Load(string path)
    {
        CalendarFile file;
        try
        {
            file = Parse(File.ReadAllText(path));
        }
        catch (JsonException e)
        {
            throw new JsonException($"Calendar file '{Path.GetFileName(path)}' is not valid JSON: {e.Message}", e);
        }

        return AcademicCalendar.FromFile(file);   // throws ArgumentException when the content is invalid
    }
}
