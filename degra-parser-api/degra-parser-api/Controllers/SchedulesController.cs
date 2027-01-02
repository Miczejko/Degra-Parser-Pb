using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using degra_parser_api.Data;

namespace degra_parser_api.Controllers
{
    [ApiController]
    [Route("api/schedules")]
    public class SchedulesController : ControllerBase
    {
        private readonly AppDbContext _db;

        public SchedulesController(AppDbContext db) => _db = db;

        // GET api/schedules - list of schedules without the parsed Data (the jsonb column is not loaded).
        // Active ones first, so a client that cuts the list drops the inactive ones.
        [HttpGet]
        public async Task<ActionResult<List<ScheduleSummaryDto>>> GetAll(CancellationToken ct)
        {
            var schedules = await _db.Schedules
                .AsNoTracking()
                .Where(s => s.Data != null)     // discovered but not downloaded yet: nothing to show
                .OrderByDescending(s => s.IsActive)
                .ThenByDescending(s => s.SyncedAt)
                .Select(s => new ScheduleSummaryDto(
                    s.Id, s.Title, s.StudyMode, s.Program, s.SemesterNumber, s.IsActive, s.SyncedAt, s.CheckedAt))
                .ToListAsync(ct);

            return Ok(schedules);
        }

        // GET api/schedules/{id} - single schedule with the parsed Data
        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ScheduleDetailDto>> GetSchedule(Guid id, CancellationToken ct)
        {
            var s = await _db.Schedules
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == id && s.Data != null, ct);

            return s is null
                ? NotFound()
                : Ok(new ScheduleDetailDto(
                    s.Id, s.Title, s.StudyMode, s.Program, s.SemesterNumber, s.IsActive, s.SyncedAt, s.CheckedAt,
                    s.SourceUrl, s.Data!));
        }
    }

    /// <summary>A schedule on the list. SyncedAt: content last changed; CheckedAt: content last confirmed current.</summary>
    public record ScheduleSummaryDto(
        Guid Id,
        string Title,
        string StudyMode,
        string Program,
        int SemesterNumber,
        bool IsActive,
        DateTimeOffset? SyncedAt,
        DateTimeOffset? CheckedAt);

    /// <summary>The same fields plus the source and the parser output. Internal fields (LastError, ContentHash) stay out.</summary>
    public record ScheduleDetailDto(
        Guid Id,
        string Title,
        string StudyMode,
        string Program,
        int SemesterNumber,
        bool IsActive,
        DateTimeOffset? SyncedAt,
        DateTimeOffset? CheckedAt,
        string SourceUrl,
        degra.parser.Schedule Data);
}
