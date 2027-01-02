using degra_parser_api.Data;
using degra_parser_api.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace degra_parser_api.Controllers
{
    /// <summary>Academic calendar for the frontend and for checking it by hand (FR-CAL-05).</summary>
    [ApiController]
    [Route("api/semesters")]
    public class SemestersController(AppDbContext db, TimeProvider time) : ControllerBase
    {
        /// <summary>The semester that contains today's date in Warsaw, with all its days; 404 between semesters.</summary>
        [HttpGet("current")]
        public async Task<ActionResult<SemesterDto>> GetCurrent(CancellationToken ct)
        {
            DateOnly today = WarsawTime.DateOf(time.GetUtcNow());

            var semester = await db.Semesters
                .AsNoTracking()
                .Include(s => s.Days)
                .SingleOrDefaultAsync(s => s.StartsOn <= today && today <= s.EndsOn, ct);

            if(semester is null)
                return NotFound();
            
            return Ok(new SemesterDto(semester.Id, semester.StartsOn, semester.EndsOn,
                semester.Days
                    .OrderBy(d => d.Date)
                    .Select(d => new AcademicDayDto(d.Date, d.Kind.ToString(), d.WeekType?.ToString(), d.Label))
                    .ToList()));
        }
    }

    public record SemesterDto(string Id, DateOnly StartsOn, DateOnly EndsOn, List<AcademicDayDto> Days);

    /// <summary>Kind: "Classes" | "Free". WeekType: "I" | "II" | "Both", null for free days (enum names, as in the database).</summary>
    public record AcademicDayDto(DateOnly Date, string Kind, string? WeekType, string? Label);
}
