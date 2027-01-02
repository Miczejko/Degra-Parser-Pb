using System.Text.Json.Serialization;
using degra_parser_api.Data;
using degra_parser_api.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace degra_parser_api.Controllers
{
    /// <summary>
    /// State of the schedule sync for the admin and an uptime monitor (FR-SYN-06, NFR-OBS-02). When the sync fails, the
    /// API keeps serving the last good schedules, so this is where a failure shows.
    /// </summary>
    [ApiController]
    [Route("health/sync")]
    public class HealthController(AppDbContext db, TimeProvider time) : ControllerBase
    {
        public static readonly TimeSpan MaxSyncAge = TimeSpan.FromHours(2);

        // The next calendar is written by hand and is published close to the start of the semester (FR-CAL-08)
        public const int CalendarWarningDays = 7;

        /// <summary>
        /// 503 only when the whole sync stands still. A single failing schedule is Degraded with 200: something is wrong
        /// with that PDF, not with the server.
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<SyncHealthDto>> GetSync(CancellationToken ct)
        {
            var now = time.GetUtcNow();

            // Inactive sources are not synced, so their old times and errors say nothing about the sync
            var sources = await db.Schedules
                .AsNoTracking()
                .Where(s => s.IsActive)
                .Select(s => new { s.CheckedAt, HasError = s.LastError != null })
                .ToListAsync(ct);

            var lastSuccessAt = sources.Max(s => s.CheckedAt);
            var withError = sources.Count(s => s.HasError);
            var warnings = new List<string>();
            if (await CalendarWarningAsync(WarsawTime.DateOf(now), ct) is { } warning)
                warnings.Add(warning);

            var status = lastSuccessAt is null || now - lastSuccessAt > MaxSyncAge ? SyncStatus.Unhealthy
                : withError > 0 || warnings.Count > 0 ? SyncStatus.Degraded
                : SyncStatus.Healthy;

            // The endpoint is public: the number of errors, not their text
            var dto = new SyncHealthDto(status, lastSuccessAt, sources.Count, withError, warnings);
            return status == SyncStatus.Unhealthy
                ? StatusCode(StatusCodes.Status503ServiceUnavailable, dto)
                : Ok(dto);
        }

        // Stays until a later semester is in the database
        private async Task<string?> CalendarWarningAsync(DateOnly today, CancellationToken ct)
        {
            var last = await db.Semesters
                .AsNoTracking()
                .OrderByDescending(s => s.EndsOn)
                .Select(s => new { s.Id, s.EndsOn })
                .FirstOrDefaultAsync(ct);

            if (last is null)
                return "No academic calendar in the database";

            var daysLeft = last.EndsOn.DayNumber - today.DayNumber;
            if (daysLeft > CalendarWarningDays)
                return null;

            var when = daysLeft switch
            {
                > 0 => $"ends on {last.EndsOn:yyyy-MM-dd}",
                0 => "ends today",
                _ => $"ended on {last.EndsOn:yyyy-MM-dd}",
            };
            return $"Semester {last.Id} {when} and the calendar of the next one is missing";
        }
    }

    [JsonConverter(typeof(JsonStringEnumConverter<SyncStatus>))]
    public enum SyncStatus
    {
        Healthy,
        Degraded,
        Unhealthy,
    }

    /// <summary>LastSuccessAt: when any active schedule was last confirmed current; null if none ever was.</summary>
    public record SyncHealthDto(
        SyncStatus Status, DateTimeOffset? LastSuccessAt, int ActiveSources, int SourcesWithError, List<string> Warnings);
}
