using degra_parser_api.Domain.Calendar;

namespace degra_parser_api.Models
{
    /// <summary>Table semesters (docs/04 §4.3). Filled by CalendarSeeder from Calendar/*.json.</summary>
    public class Semester
    {
        public string Id { get; set; } = string.Empty;   // e.g. "2026-zima", same as the file name
        public DateOnly StartsOn { get; set; }
        public DateOnly EndsOn { get; set; }

        public List<AcademicDay> Days { get; set; } = [];
    }

    /// <summary>Table academic_days: one row per day of a semester. The date is the primary key.</summary>
    public class AcademicDay
    {
        public DateOnly Date { get; set; }
        public string SemesterId { get; set; } = string.Empty;
        public DayKind Kind { get; set; }
        public WeekType? WeekType { get; set; }          // null for free days
        public string? Label { get; set; }               // e.g. "Przerwa świąteczna"
    }
}
