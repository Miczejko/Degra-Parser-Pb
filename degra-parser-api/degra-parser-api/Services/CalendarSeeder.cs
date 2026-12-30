using degra_parser_api.Data;
using degra_parser_api.Domain.Calendar;
using degra_parser_api.Models;
using Microsoft.EntityFrameworkCore;

namespace degra_parser_api.Services
{
    /// <summary>
    /// Writes one semester into semesters / academic_days. Idempotent (FR-CAL-02): running it again with the
    /// same calendar gives the same state, and a corrected calendar replaces the old days.
    /// </summary>
    public class CalendarSeeder(AppDbContext db)
    {
        public async Task SeedAsync(AcademicCalendar calendar, CancellationToken ct)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var semester = await db.Semesters.FindAsync([calendar.SemesterId], ct);
            if (semester is null)
            {
                semester = new Semester { Id = calendar.SemesterId, StartsOn = calendar.StartsOn, EndsOn = calendar.EndsOn };
                await db.Semesters.AddAsync(semester, ct);
            }
            else
            {
                semester.StartsOn = calendar.StartsOn;
                semester.EndsOn = calendar.EndsOn;
            }


            await db.AcademicDays.Where(d => d.SemesterId == calendar.SemesterId
                        || (d.Date >= calendar.StartsOn && d.Date <= calendar.EndsOn))
                        .ExecuteDeleteAsync(ct);

            db.AcademicDays.AddRange(calendar.Days.Select(d => new AcademicDay
            {
                Date = d.Date,
                SemesterId = calendar.SemesterId,
                Kind = d.Kind,
                WeekType = d.WeekType,
                Label = d.Label
            }));

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
    }
}
