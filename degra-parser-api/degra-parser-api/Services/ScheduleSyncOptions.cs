using degra.parser;
using Microsoft.Extensions.Options;

namespace degra_parser_api.Services
{
    public class ScheduleSyncOptions
    {
        public const string SectionName = "ScheduleSync";

        // How often the PDFs are checked
        public int IntervalMinutes { get; set; } = 60;

        // PDF URLs on the degra site, one per schedule
        public List<string> Urls { get; set; } = [];

        // Week of the top-left triangle in a split cell, for every schedule without an override (WeekI or WeekII)
        public WeekPattern TopLeftTriangleWeek { get; set; } = WeekPattern.WeekI;

        // Per-schedule exceptions: key = start of the PDF file name ("isi" = all isi*.pdf, "isi5" = only isi5.pdf),
        // value = week of the top-left triangle. The longest matching key wins.
        // Keyed by file name until sources carry program metadata (T1.6).
        public Dictionary<string, WeekPattern> TriangleWeekOverrides { get; set; } = [];

        /// <summary>Parser options for the PDF at <paramref name="url"/>.</summary>
        public ParseOptions ParseOptionsFor(string url)
        {
            var fileName = FileNameOf(url);
            var match = TriangleWeekOverrides
                .Where(o => fileName.StartsWith(o.Key, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(o => o.Key.Length)
                .Select(o => (WeekPattern?)o.Value)
                .FirstOrDefault();

            return new ParseOptions { TopLeftTriangleWeek = match ?? TopLeftTriangleWeek };
        }

        // "https://degra.../doc/isi5.pdf?id=123" -> "isi5"
        private static string FileNameOf(string url) =>
            Path.GetFileNameWithoutExtension(Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.AbsolutePath : url);
    }

    /// <summary>Checked at startup (ValidateOnStart), so a wrong setting stops the API instead of a silent bad parse.</summary>
    public class ScheduleSyncOptionsValidator : IValidateOptions<ScheduleSyncOptions>
    {
        public ValidateOptionsResult Validate(string? name, ScheduleSyncOptions options)
        {
            var errors = new List<string>();

            if (!IsTriangleWeek(options.TopLeftTriangleWeek))
                errors.Add($"{ScheduleSyncOptions.SectionName}:{nameof(options.TopLeftTriangleWeek)} must be " +
                           $"WeekI or WeekII, was {options.TopLeftTriangleWeek}");

            foreach (var (key, week) in options.TriangleWeekOverrides)
            {
                if (string.IsNullOrWhiteSpace(key))
                    errors.Add($"{ScheduleSyncOptions.SectionName}:{nameof(options.TriangleWeekOverrides)} " +
                               "has an empty key");
                if (!IsTriangleWeek(week))
                    errors.Add($"{ScheduleSyncOptions.SectionName}:{nameof(options.TriangleWeekOverrides)}:{key} " +
                               $"must be WeekI or WeekII, was {week}");
            }

            return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
        }

        private static bool IsTriangleWeek(WeekPattern week) => week is WeekPattern.WeekI or WeekPattern.WeekII;
    }
}
