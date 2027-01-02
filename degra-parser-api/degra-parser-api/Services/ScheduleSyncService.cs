using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ParseOptions = degra.parser.ParseOptions;
using PlanParser = degra.parser.PlanParser;
using degra_parser_api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace degra_parser_api.Services
{
    /// <summary>
    /// Periodically downloads the PDF of every active source in <c>schedules</c> (rows added by
    /// <see cref="SourceDiscoveryService"/>) and, when a PDF changed, parses it and stores the result in that row.
    /// </summary>
    public class ScheduleSyncService(
        IServiceScopeFactory scopeFactory,
        IHttpClientFactory httpFactory,
        TimeProvider time,
        IOptions<ScheduleSyncOptions> options,
        SourceDiscoveryGate gate,
        ILogger<ScheduleSyncService> logger) : BackgroundService
    {
        // Longest wait for the first discovery round at startup; then the sync uses the sources already stored
        public static readonly TimeSpan DiscoveryWaitTimeout = TimeSpan.FromMinutes(5);

        private readonly ScheduleSyncOptions _options = options.Value;

        protected override async Task ExecuteAsync(CancellationToken ct)
        {
            var interval = TimeSpan.FromMinutes(Math.Max(1, _options.IntervalMinutes));
            logger.LogInformation("Schedule sync started: every {Interval}, after the first source discovery", interval);

            // Otherwise the first round reads the sources before discovery has saved them
            if (!await gate.WaitForFirstRoundAsync(DiscoveryWaitTimeout, time, ct))
                logger.LogWarning("Source discovery did not finish within {Timeout}; syncing the stored sources",
                    DiscoveryWaitTimeout);

            await SyncAllAsync(ct);

            using var timer = new PeriodicTimer(interval, time);
            while (await timer.WaitForNextTickAsync(ct))
            {
                await SyncAllAsync(ct);
            }
        }

        // Public so tests can run exactly one round without waiting for the timer
        public async Task SyncAllAsync(CancellationToken ct)
        {
            List<(Guid Id, string Url)> sources;
            try
            {
                using var scope = scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                sources = (await db.Schedules
                        .AsNoTracking()
                        .Where(s => s.IsActive)
                        .OrderBy(s => s.SourceUrl)
                        .Select(s => new { s.Id, s.SourceUrl })   // not the jsonb column
                        .ToListAsync(ct))
                    .Select(s => (s.Id, s.SourceUrl))
                    .ToList();
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Caught so a DB error does not stop the service (and with it the host) until the next round
                logger.LogError(ex, "Sync round skipped: cannot read sources");
                return;
            }

            logger.LogInformation("Sync round started: {Count} active source(s)", sources.Count);

            // One after another, never in parallel (NFR-EXT-01)
            foreach (var (id, url) in sources)
            {
                try
                {
                    await SyncOneAsync(id, url, ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "[{Url}] Sync failed", url);
                    await SaveErrorAsync(id, url, ex, ct);
                }
            }

            logger.LogInformation("Sync round finished");
        }

        public static string ContentHash(byte[] pdf, ParseOptions options)
        {
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            sha.AppendData(pdf);
            sha.AppendData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(options)));
            return Convert.ToHexString(sha.GetHashAndReset());
        }

        // Only LastError changes: the old data stays served, and CheckedAt keeps the time it was last confirmed
        private async Task SaveErrorAsync(Guid id, string url, Exception error, CancellationToken ct)
        {
            try
            {
                // New context: the one that failed may still hold changes that cannot be saved
                using var scope = scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await db.Schedules
                    .Where(s => s.Id == id)
                    .ExecuteUpdateAsync(u => u.SetProperty(s => s.LastError, error.Message), ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // E.g. the database is down, which may be why the sync failed; the other sources still get their turn
                logger.LogError(ex, "[{Url}] Saving the sync error failed", url);
            }
        }

        private async Task SyncOneAsync(Guid id, string url, CancellationToken ct)
        {
            logger.LogInformation("[{Url}] Downloading", url);
            var client = httpFactory.CreateClient();
            var bytes = await client.GetByteArrayAsync(url, ct);
            logger.LogInformation("[{Url}] Downloaded {Size} bytes", url, bytes.Length);

            var parseOptions = _options.ParseOptionsFor(url);
            var hash = ContentHash(bytes, parseOptions);

            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var existing = await db.Schedules.FirstOrDefaultAsync(s => s.Id == id, ct);
            if (existing is null)
            {
                logger.LogInformation("[{Url}] Source removed during the round, skipping", url);
                return;
            }

            // Saved only if the rest succeeds
            var now = time.GetUtcNow();
            existing.CheckedAt = now;
            existing.LastError = null;

            if (existing.ContentHash == hash)
            {
                await db.SaveChangesAsync(ct);
                logger.LogInformation("[{Url}] Unchanged (hash {Hash}), skipping", url, hash[..8]);
                return;
            }

            logger.LogInformation("[{Url}] {Reason}, parsing",
                url, existing.Data is null ? "New source" : "PDF changed");

            var tempPath = Path.Combine(Path.GetTempPath(), $"degra-{Guid.NewGuid():N}.pdf");
            try
            {
                await File.WriteAllBytesAsync(tempPath, bytes, ct);
                var parsed = PlanParser.Parse(tempPath, parseOptions);
                logger.LogInformation("[{Url}] Parsed {Entries} entries, {Warnings} warning(s)",
                    url, parsed.Entries.Count, parsed.Warnings.Count);
                foreach (var warning in parsed.Warnings)
                    logger.LogWarning("[{Url}] Parser warning: {Warning}", url, warning);

                existing.Title = parsed.Title ?? existing.Title;
                existing.SyncedAt = now;
                existing.ContentHash = hash;
                existing.Data = parsed;

                await db.SaveChangesAsync(ct);
                logger.LogInformation("[{Url}] Saved to database", url);
            }
            finally
            {
                File.Delete(tempPath);
            }
        }
    }
}
