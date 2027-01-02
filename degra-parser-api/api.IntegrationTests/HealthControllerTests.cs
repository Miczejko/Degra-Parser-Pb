using System.Net;
using System.Text.Json;
using degra_parser_api.Controllers;
using degra_parser_api.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Xunit;

/// <summary>GET /health/sync (FR-SYN-06, NFR-OBS-02, FR-CAL-08). Every test starts with an empty database.</summary>
public class HealthControllerTests(PostgresFixture fx) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    public async Task InitializeAsync()
    {
        await using var db = fx.CreateContext();
        await db.Schedules.ExecuteDeleteAsync();
        await db.Semesters.ExecuteDeleteAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task AddSourceAsync(DateTimeOffset? checkedAt, string? error = null, bool active = true)
    {
        await using var db = fx.CreateContext();
        db.Schedules.Add(new Schedule
        {
            Id = Guid.NewGuid(), Title = "Plan", SourceUrl = $"https://degra.test/{Guid.NewGuid():N}.pdf",
            CheckedAt = checkedAt, LastError = error, IsActive = active,
        });
        await db.SaveChangesAsync();
    }

    private async Task AddSemesterAsync(string id, DateOnly startsOn, DateOnly endsOn)
    {
        await using var db = fx.CreateContext();
        db.Semesters.Add(new Semester { Id = id, StartsOn = startsOn, EndsOn = endsOn });
        await db.SaveChangesAsync();
    }

    private Task AddWinterAsync() => AddSemesterAsync("zima", new DateOnly(2026, 10, 1), new DateOnly(2027, 2, 3));

    private async Task<(int Code, SyncHealthDto Body)> GetAsync(DateTimeOffset? now = null)
    {
        await using var db = fx.CreateContext();
        var controller = new HealthController(db, new FakeTimeProvider(now ?? Now));
        var result = Assert.IsAssignableFrom<ObjectResult>((await controller.GetSync(CancellationToken.None)).Result);
        return (result.StatusCode!.Value, Assert.IsType<SyncHealthDto>(result.Value));
    }

    [Fact]
    public async Task Healthy_when_every_source_was_checked_recently()
    {
        await AddWinterAsync();
        await AddSourceAsync(Now.AddMinutes(-20));
        await AddSourceAsync(Now.AddMinutes(-5));

        var (code, body) = await GetAsync();

        Assert.Equal((200, SyncStatus.Healthy), (code, body.Status));
        Assert.Equal(Now.AddMinutes(-5), body.LastSuccessAt);    // the newest one
        Assert.Equal((2, 0), (body.ActiveSources, body.SourcesWithError));
        Assert.Empty(body.Warnings);
    }

    [Theory]
    [InlineData(0, 200, SyncStatus.Healthy)]        // exactly 2 h
    [InlineData(1, 503, SyncStatus.Unhealthy)]
    public async Task Unhealthy_when_the_last_success_is_older_than_2_hours(int extraSeconds, int code, SyncStatus status)
    {
        await AddWinterAsync();
        await AddSourceAsync(Now.AddHours(-2).AddSeconds(-extraSeconds));

        var (actualCode, body) = await GetAsync();

        Assert.Equal((code, status), (actualCode, body.Status));
    }

    [Theory]
    [InlineData(false)]    // empty table
    [InlineData(true)]     // discovered, not downloaded yet
    public async Task Unhealthy_when_nothing_was_ever_synced(bool hasSource)
    {
        await AddWinterAsync();
        if (hasSource) await AddSourceAsync(checkedAt: null);

        var (code, body) = await GetAsync();

        Assert.Equal((503, SyncStatus.Unhealthy), (code, body.Status));
        Assert.Null(body.LastSuccessAt);
    }

    [Fact]
    public async Task One_failing_source_is_degraded_but_still_200()
    {
        await AddWinterAsync();
        await AddSourceAsync(Now.AddMinutes(-5));
        await AddSourceAsync(Now.AddDays(-3), error: "HTTP 500");

        var (code, body) = await GetAsync();

        Assert.Equal((200, SyncStatus.Degraded), (code, body.Status));
        Assert.Equal((2, 1), (body.ActiveSources, body.SourcesWithError));
    }

    [Fact]
    public async Task Inactive_sources_are_ignored()
    {
        await AddWinterAsync();
        await AddSourceAsync(Now.AddHours(-3));
        await AddSourceAsync(Now, error: "HTTP 404", active: false);

        var (code, body) = await GetAsync();

        Assert.Equal(503, code);
        Assert.Equal(Now.AddHours(-3), body.LastSuccessAt);
        Assert.Equal((1, 0), (body.ActiveSources, body.SourcesWithError));
    }

    [Theory]
    [InlineData("2027-01-26T22:59:00Z", null)]              // 23:59 in Warsaw, 8 days left
    [InlineData("2027-01-26T23:00:00Z", "ends on 2027-02-03")]   // midnight in Warsaw, 7 days left
    [InlineData("2027-02-03T12:00:00Z", "ends today")]
    [InlineData("2027-02-04T12:00:00Z", "ended on 2027-02-03")]
    public async Task Warns_about_a_missing_calendar_from_7_days_before_the_semester_ends(string instant, string? text)
    {
        var now = DateTimeOffset.Parse(instant);
        await AddWinterAsync();
        await AddSourceAsync(now);

        var (code, body) = await GetAsync(now);

        Assert.Equal(200, code);
        Assert.Equal(text is null ? SyncStatus.Healthy : SyncStatus.Degraded, body.Status);
        if (text is null) Assert.Empty(body.Warnings);
        else Assert.Contains(text, Assert.Single(body.Warnings));
    }

    [Fact]
    public async Task No_calendar_warning_when_the_next_semester_is_in_the_database()
    {
        var now = new DateTimeOffset(2027, 2, 3, 12, 0, 0, TimeSpan.Zero);
        await AddWinterAsync();
        await AddSemesterAsync("lato", new DateOnly(2027, 2, 22), new DateOnly(2027, 6, 30));
        await AddSourceAsync(now);

        Assert.Equal(SyncStatus.Healthy, (await GetAsync(now)).Body.Status);
    }

    [Fact]
    public async Task Warns_when_there_is_no_calendar_at_all()
    {
        await AddSourceAsync(Now);

        var (_, body) = await GetAsync();

        Assert.Equal(SyncStatus.Degraded, body.Status);
        Assert.Contains("No academic calendar", Assert.Single(body.Warnings));
    }

    // Through the real HTTP pipeline: route, status code, JSON, and no error text in a public response
    [Fact]
    public async Task Endpoint_returns_json_without_the_error_text()
    {
        await AddWinterAsync();
        await AddSourceAsync(Now.AddHours(-3), error: "secret-detail");
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:Default", fx.ConnectionString);
            b.ConfigureTestServices(services =>
            {
                // Only ours (sync, discovery, calendar seed): the web server is a hosted service too
                foreach (var own in services.Where(s => s.ServiceType == typeof(IHostedService)
                             && s.ImplementationType?.Assembly == typeof(Program).Assembly).ToList())
                    services.Remove(own);
                services.Replace(ServiceDescriptor.Singleton<TimeProvider>(new FakeTimeProvider(Now)));
            });
        });

        using var response = await factory.CreateClient().GetAsync("/health/sync");
        var json = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.DoesNotContain("secret-detail", json);
        var root = JsonDocument.Parse(json).RootElement;
        Assert.Equal("Unhealthy", root.GetProperty("status").GetString());
        Assert.Equal(1, root.GetProperty("sourcesWithError").GetInt32());
    }
}
