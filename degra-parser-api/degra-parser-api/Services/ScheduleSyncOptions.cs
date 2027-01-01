using degra.parser;
using Microsoft.Extensions.Options;

namespace degra_parser_api.Services
{
    public class ScheduleSyncOptions
    {
        public const string SectionName = "ScheduleSync";

        // How often the PDFs are checked (FR-SYN-01: 15 min by default; degra is not asked more often, NFR-EXT-01)
        public int IntervalMinutes { get; set; } = 15;

        public int DiscoveryIntervalMinutes { get; set; } = 60*6; //6h

        // Sent with every request to degra (NFR-EXT-02): app name and repository link, no personal data
        public string UserAgent { get; set; } = "PlanPB/1.0 (+https://github.com/Miczejko/Degra-Parser-Pb)";

        // Degra page that lists the full-time schedule PDFs; read by SourceDiscoveryService
        public string ListPageUrl { get; set; } = "https://degra.wi.pb.edu.pl/rozklady/rozklad.php?page=st";

        // Programs whose schedules are synced, as codes built from the list page (program prefix + degree):
        // INF1, INF2, IE1, MS1, MS2, DS1, CYB1. Empty here on purpose: the config binder appends to a pre-filled
        // collection, so a default in the initializer could not be replaced. Use ProgramsToSync.
        public string[] Programs { get; set; } = [];

        public static readonly string[] DefaultPrograms = ["INF1", "INF2"];

        /// <summary><see cref="Programs"/> from config, or <see cref="DefaultPrograms"/> when none is set.</summary>
        public IReadOnlyList<string> ProgramsToSync => Programs.Length > 0 ? Programs : DefaultPrograms;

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

            if (!Uri.TryCreate(options.ListPageUrl, UriKind.Absolute, out var listPage) ||
                listPage.Scheme is not ("http" or "https"))
                errors.Add($"{ScheduleSyncOptions.SectionName}:{nameof(options.ListPageUrl)} must be an absolute " +
                           $"http(s) URL, was \"{options.ListPageUrl}\"");

            if (string.IsNullOrWhiteSpace(options.UserAgent) ||
                !new HttpRequestMessage().Headers.UserAgent.TryParseAdd(options.UserAgent))
                errors.Add($"{ScheduleSyncOptions.SectionName}:{nameof(options.UserAgent)} must be a valid " +
                           $"User-Agent like \"PlanPB/1.0 (+https://...)\", was \"{options.UserAgent}\"");

            if (options.Programs.Any(string.IsNullOrWhiteSpace))
                errors.Add($"{ScheduleSyncOptions.SectionName}:{nameof(options.Programs)} has an empty entry");

            return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
        }

        private static bool IsTriangleWeek(WeekPattern week) => week is WeekPattern.WeekI or WeekPattern.WeekII;
    }
}
