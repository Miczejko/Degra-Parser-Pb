using ParsedSchedule = degra.parser.Schedule;

namespace degra_parser_api.Models
{
    public class Schedule
    {
        public Guid Id { get; set; }
        public string Title { get; set; } = string.Empty;
        // When the stored content last changed; null until the first successful sync
        public DateTimeOffset? SyncedAt { get; set; }
        // When the sync last confirmed that the content is current, also if nothing changed. A failed attempt does not
        // move it, so an old value means the data may be stale.
        public DateTimeOffset? CheckedAt { get; set; }
        // Why the last sync attempt failed; null after a successful one. For the admin, not served by the API.
        public string? LastError { get; set; }
        // Parser output; null for a source found by discovery that the sync has not downloaded yet
        public ParsedSchedule? Data { get; set; }

        // Current URL of the PDF, with degra's "?id=" query. Discovery matches rows by the path without the query,
        // since the id changes even when the PDF does not, and then stores the latest URL here.
        public string SourceUrl { get; set; } = string.Empty;
        // SHA256 (hex) of the downloaded PDF, used to detect changes; empty until the first sync
        public string ContentHash { get; set; } = string.Empty;

        // Source metadata from the degra list page (FR-SYN-07); empty / 0 for rows that discovery has not seen yet
        public string StudyMode { get; set; } = "";      // "stacjonarne"
        public string Program { get; set; } = "";        // program code as in ScheduleSync:Programs, e.g. "INF1"
        public int SemesterNumber { get; set; }
        // False once the PDF is no longer listed on degra; inactive sources are not downloaded
        public bool IsActive { get; set; } = true;
    }
}
