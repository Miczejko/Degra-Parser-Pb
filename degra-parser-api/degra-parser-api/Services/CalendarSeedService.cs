using Npgsql;

namespace degra_parser_api.Services
{
    /// <summary>
    /// Seeds the academic calendar from Calendar/*.json once, at startup (FR-CAL-02).
    /// An invalid file stops the application (like ValidateOnStart). A database problem (tables missing because
    /// migrations were not applied, or the database is down) is logged as an error and the API still starts:
    /// the seed runs again on the next start.
    /// Not covered by automated tests: check by hand (run the API, call GET /api/semesters/current).
    /// </summary>
    public class CalendarSeedService(IServiceScopeFactory scopes, ILogger<CalendarSeedService> logger) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancellationToken)
        {
            // Not inside the try: an invalid calendar file must stop the start, not be logged and ignored.
            var calendars = CalendarFileReader.LoadAll(Path.Combine(AppContext.BaseDirectory, "Calendar"));

            try
            {
                foreach (var calendar in calendars)
                {
                    // DbContext is scoped and this service is a singleton, so it needs its own scope.
                    // One scope per semester: each seed starts with an empty change tracker.
                    await using var scope = scopes.CreateAsyncScope();
                    var seeder = ActivatorUtilities.CreateInstance<CalendarSeeder>(scope.ServiceProvider);
                    await seeder.SeedAsync(calendar, cancellationToken);
                }

                logger.LogInformation("Academic calendar seeded: {Count} semester(s) ({Ids}).",
                    calendars.Count, string.Join(", ", calendars.Select(c => c.SemesterId)));
            }
            catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.UndefinedTable)
            {
                logger.LogError(e, "Academic calendar not seeded: its tables are missing. Apply the EF Core migrations.");
            }
            catch (NpgsqlException e)
            {
                logger.LogError(e, "Academic calendar not seeded: the database is not available.");
            }
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
