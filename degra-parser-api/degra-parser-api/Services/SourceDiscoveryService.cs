using degra_parser_api.Data;
using degra_parser_api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using degra_parser_api.Domain;

namespace degra_parser_api.Services
{
    /// <summary>
    /// Periodically reads the degra list page (<see cref="ScheduleSyncOptions.ListPageUrl"/>)
    /// and finds the schedule PDFs on it (FR-SYN-01, FR-SYN-07).
    /// </summary>
    public class SourceDiscoveryService(
        IServiceScopeFactory scopeFactory,
        IHttpClientFactory httpFactory,
        TimeProvider time,
        IOptions<ScheduleSyncOptions> options,
        SourceDiscoveryGate gate,
        ILogger<SourceDiscoveryService> logger) : BackgroundService
    {
        private readonly ScheduleSyncOptions _options = options.Value;

        protected override async Task ExecuteAsync(CancellationToken ct)
        {
            var interval = TimeSpan.FromMinutes(Math.Max(1, _options.DiscoveryIntervalMinutes));
            logger.LogInformation("Source discovery started: {Url}, every {Interval}",
                _options.ListPageUrl, interval);

            try
            {
                await DiscoverAllAsync(ct);
            }
            finally
            {
                // The first sync round waits for this, also when the round failed (it then uses the stored sources)
                gate.FirstRoundFinished();
            }

            using var timer = new PeriodicTimer(interval, time);
            while (await timer.WaitForNextTickAsync(ct))
            {
                await DiscoverAllAsync(ct);
            }
        }

        /// <summary>
        /// Runs one discovery round: downloads the list page once, keeps the schedules of the configured programs
        /// and saves them (<see cref="SaveSourcesAsync"/>). Returns the saved sources, or null when nothing was
        /// saved (page not downloaded, no schedule found on it, DB error), so the rows stay as they were.
        /// Public so tests can run one round without the timer.
        /// </summary>
        public async Task<IReadOnlyList<DiscoveredSource>?> DiscoverAllAsync(CancellationToken ct)
        {
            var listPage = _options.ListPageUrl;
            logger.LogInformation("[{Url}] Discovery round started", listPage);

            DiscoveryResult result;
            try
            {
                var (html, pageUrl) = await DownloadListPageAsync(listPage, ct);
                result = DiscoverUrls.ParsePdfUrls(html, pageUrl);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "[{Url}] Discovery failed", listPage);
                return null;
            }

            foreach (var warning in result.Warnings)
                logger.LogWarning("[{Url}] List page warning: {Warning}", listPage, warning);

            // No schedule at all means the page changed, not that every plan vanished: keep the last data (NFR-EXT-03)
            if (result.Sources.Count == 0)
                return null;

            var wanted = result.Sources
                .Where(s => _options.ProgramsToSync.Contains(s.Program, StringComparer.OrdinalIgnoreCase))
                .ToList();
            logger.LogInformation("[{Url}] {Count} schedule(s) found, {Wanted} in programs {Programs}",
                listPage, result.Sources.Count, wanted.Count, string.Join(", ", _options.ProgramsToSync));

            try
            {
                await SaveSourcesAsync(wanted, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Caught so a DB error does not stop the service (and with it the host) until the next round
                logger.LogError(ex, "[{Url}] Saving discovered sources failed", listPage);
                return null;
            }

            return wanted;
        }

        /// <summary>
        /// Makes the <c>schedules</c> rows match <paramref name="found"/>: a new PDF gets a row without data (the sync
        /// downloads it), a listed one gets its current URL and metadata and becomes active, and a row whose PDF is no
        /// longer listed becomes inactive. Rows are matched by URL path, because the "?id=" query on degra changes
        /// even when the PDF does not (seen live: a new id on each list page, the old one still serves the same file).
        /// Public so tests can call it without the list page.
        /// </summary>
        public async Task SaveSourcesAsync(IReadOnlyList<DiscoveredSource> found, CancellationToken ct)
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // A few dozen rows, every 6 h: loading them is simpler than matching paths in SQL
            var rows = await db.Schedules.ToListAsync(ct);
            var byPath = rows
                .GroupBy(r => PathOf(r.SourceUrl))
                .ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.UpdatedAt).First());

            var now = time.GetUtcNow();
            var listed = new HashSet<Guid>();
            int added = 0, deactivated = 0;

            foreach (var source in found.DistinctBy(s => s.Path))
            {
                var url = source.PdfUrl.ToString();
                if (!byPath.TryGetValue(source.Path, out var row))
                {
                    row = new Schedule { Id = Guid.NewGuid(), Title = source.Label, UpdatedAt = now };
                    db.Schedules.Add(row);
                    added++;
                    logger.LogInformation("[{Url}] New source ({Program}, semester {Semester})",
                        url, source.Program, source.SemesterNo);
                }
                else if (row.SourceUrl != url)
                {
                    // New "?id=" on (almost) every round, usually for the same PDF: Debug, not to flood the logs.
                    // The sync compares the content hash and re-parses only if the PDF changed.
                    logger.LogDebug("[{Url}] Source URL changed from {OldUrl}", url, row.SourceUrl);
                }

                row.SourceUrl = url;
                row.StudyMode = source.StudyMode;
                row.Program = source.Program;
                row.SemesterNumber = source.SemesterNo;
                row.IsActive = true;
                listed.Add(row.Id);
            }

            foreach (var row in rows.Where(r => r.IsActive && !listed.Contains(r.Id)))
            {
                row.IsActive = false;
                deactivated++;
                logger.LogInformation("[{Url}] Source no longer listed, marked inactive", row.SourceUrl);
            }

            await db.SaveChangesAsync(ct);
            logger.LogInformation("Sources saved: {Listed} listed ({Added} new), {Deactivated} marked inactive",
                listed.Count, added, deactivated);
        }

        // "https://degra.../doc/isi5.pdf?id=123" -> "/rozklady/doc/isi5.pdf"
        private static string PathOf(string url) =>
            Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.AbsolutePath : url;

        // Returns the page HTML and the URL relative links resolve against: the final one after redirects, if any
        private async Task<(string Html, Uri PageUrl)> DownloadListPageAsync(string listPage, CancellationToken ct)
        {
            var page = new Uri(listPage, UriKind.Absolute);
            var client = httpFactory.CreateClient();
            using var response = await client.GetAsync(page, ct);
            response.EnsureSuccessStatusCode();
            var html = await response.Content.ReadAsStringAsync(ct);
            return (html, response.RequestMessage?.RequestUri ?? page);
        }
    }
}
