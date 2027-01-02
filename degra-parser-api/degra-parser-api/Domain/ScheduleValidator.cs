using degra.parser;

namespace degra_parser_api.Domain;

/// <summary>
/// Decides whether a parsed schedule may replace the stored one (FR-SYN-03), so a broken PDF or a changed PDF format
/// does not overwrite good data.
/// </summary>
public static class ScheduleValidator
{
    /// <summary>Largest share of the old classes that may disappear in one change; exactly this share still passes.</summary>
    public const int MaxMissingPercent = 30;

    /// <param name="next">The new parser output.</param>
    /// <param name="previous">The stored version to compare with, or null to skip the comparison.</param>
    /// <returns>Why <paramref name="next"/> is rejected, or null when it is accepted.</returns>
    public static string? RejectionReason(Schedule next, Schedule? previous)
    {
        if (next.Entries.Count == 0)
            return "No classes found in the PDF";

        if (previous is null)
            return null;

        // Distinct keys: a class held twice a week is one class, and a new time, room or teacher is not a loss
        var oldKeys = previous.Entries.Select(ClassKey.From).ToHashSet();
        var missing = oldKeys.Except(next.Entries.Select(ClassKey.From)).Count();

        return missing * 100 > oldKeys.Count * MaxMissingPercent
            ? $"{missing} of {oldKeys.Count} classes disappeared (more than {MaxMissingPercent}%)"
            : null;
    }
}
