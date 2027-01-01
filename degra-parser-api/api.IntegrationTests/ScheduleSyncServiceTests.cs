using System.Collections.Concurrent;
using System.Net;
using degra.parser;
using degra_parser_api.Data;
using degra_parser_api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

public class ScheduleSyncServiceTests(PostgresFixture fx) : IClassFixture<PostgresFixture>
{
    // ---- Test doubles --------------------------------------------------------------

    // Fake "degra website": url -> PDF bytes (or an error status when the url is unknown)
    private sealed class FakeSite : HttpMessageHandler
    {
        public Dictionary<string, byte[]> Files { get; } = new();
        public ConcurrentQueue<string> Requested { get; } = new();   // read while the service runs

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var url = request.RequestUri!.ToString();
            Requested.Enqueue(url);
            return Task.FromResult(Files.TryGetValue(url, out var bytes)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) }
                : new HttpResponseMessage(HttpStatusCode.InternalServerError));
        }
    }

    private sealed class FakeHttpFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    // Clock we can move by hand, so "UpdatedAt" assertions are deterministic
    private sealed class ManualTime(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = start;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    // ---- Helpers -------------------------------------------------------------------

    private static byte[] Pdf(string name) => File.ReadAllBytes(Path.Combine("TestData", name));

    private static string Hash(byte[] pdf) => ScheduleSyncService.ContentHash(pdf, ParseOptions.Default);

    // Each test uses its own unique URL, so tests sharing one database don't affect each other
    private static string NewUrl() => $"https://degra.test/{Guid.NewGuid():N}.pdf";

    // A source as discovery adds it: a row without data. Returns its URL.
    private async Task<string> AddSourceAsync(string url, bool active = true)
    {
        await using var db = fx.CreateContext();
        db.Schedules.Add(new degra_parser_api.Models.Schedule
        {
            Id = Guid.NewGuid(), SourceUrl = url, Title = "Semestr V", UpdatedAt = DateTimeOffset.UnixEpoch,
            Program = "INF1", SemesterNumber = 5, IsActive = active,
        });
        await db.SaveChangesAsync();
        return url;
    }

    private ScheduleSyncService CreateService(FakeSite site, ManualTime time) =>
        CreateService(site, time, new ScheduleSyncOptions());

    private ScheduleSyncService CreateService(
        FakeSite site, ManualTime time, ScheduleSyncOptions syncOptions, SourceDiscoveryGate? gate = null)
    {
        var services = new ServiceCollection()
            .AddDbContext<AppDbContext>(o => o.UseNpgsql(fx.ConnectionString))
            .BuildServiceProvider();

        var options = Options.Create(syncOptions);

        return new ScheduleSyncService(
            services.GetRequiredService<IServiceScopeFactory>(),
            new FakeHttpFactory(site),
            time,
            options,
            gate ?? new SourceDiscoveryGate(),
            NullLogger<ScheduleSyncService>.Instance);
    }

    // ---- Tests ---------------------------------------------------------------------

    [Fact]
    public async Task New_source_is_parsed_into_its_row()
    {
        var url = await AddSourceAsync(NewUrl());
        var pdf = Pdf("isi5.pdf");
        var site = new FakeSite { Files = { [url] = pdf } };
        var time = new ManualTime(new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero));

        await CreateService(site, time).SyncAllAsync(CancellationToken.None);

        await using var db = fx.CreateContext();
        var row = await db.Schedules.SingleAsync(s => s.SourceUrl == url);

        Assert.Equal(Hash(pdf), row.ContentHash);
        Assert.Equal(time.Now, row.UpdatedAt);
        Assert.NotEmpty(row.Data!.Entries);
    }

    [Fact]
    public async Task Unchanged_pdf_leaves_row_untouched()
    {
        var url = await AddSourceAsync(NewUrl());
        var site = new FakeSite { Files = { [url] = Pdf("isi5.pdf") } };
        var time = new ManualTime(new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero));
        var service = CreateService(site, time);

        await service.SyncAllAsync(CancellationToken.None);
        var firstUpdate = time.Now;

        time.Now = firstUpdate.AddHours(1);          // an hour passes, the PDF stays the same
        await service.SyncAllAsync(CancellationToken.None);

        await using var db = fx.CreateContext();
        var rows = await db.Schedules.Where(s => s.SourceUrl == url).ToListAsync();

        var row = Assert.Single(rows);
        Assert.Equal(firstUpdate, row.UpdatedAt);    // not rewritten
    }

    [Fact]
    public async Task Changed_pdf_updates_the_same_row()
    {
        var url = await AddSourceAsync(NewUrl());
        var site = new FakeSite { Files = { [url] = Pdf("isi5.pdf") } };
        var time = new ManualTime(new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero));
        var service = CreateService(site, time);

        await service.SyncAllAsync(CancellationToken.None);
        Guid firstId;
        await using (var db = fx.CreateContext())
            firstId = (await db.Schedules.SingleAsync(s => s.SourceUrl == url)).Id;

        // Same URL, but degra published a different PDF
        var newPdf = Pdf("isi1.pdf");
        site.Files[url] = newPdf;
        time.Now = time.Now.AddHours(1);
        await service.SyncAllAsync(CancellationToken.None);

        await using var read = fx.CreateContext();
        var row = Assert.Single(await read.Schedules.Where(s => s.SourceUrl == url).ToListAsync());

        Assert.Equal(firstId, row.Id);               // upsert, not a second row
        Assert.Equal(Hash(newPdf), row.ContentHash);
        Assert.Equal(time.Now, row.UpdatedAt);
    }

    [Fact]
    public async Task Failing_download_does_not_block_other_sources()
    {
        var broken = await AddSourceAsync(NewUrl()); // not in FakeSite -> HTTP 500
        var good = await AddSourceAsync(NewUrl());
        var site = new FakeSite { Files = { [good] = Pdf("isi5.pdf") } };
        var time = new ManualTime(DateTimeOffset.UtcNow);

        // must not throw, and the second URL must still be processed
        await CreateService(site, time).SyncAllAsync(CancellationToken.None);

        await using var db = fx.CreateContext();
        Assert.Null((await db.Schedules.SingleAsync(s => s.SourceUrl == broken)).Data);   // stays not downloaded
        Assert.NotNull((await db.Schedules.SingleAsync(s => s.SourceUrl == good)).Data);
    }

    // isi5: "Systemy mobilne" (SM) has Skoczylas in the top-left triangle
    private static async Task<WeekPattern> SkoczylasWeekAsync(PostgresFixture fx, string url)
    {
        await using var db = fx.CreateContext();
        var row = await db.Schedules.SingleAsync(s => s.SourceUrl == url);
        return row.Data!.Entries.First(e => e.SubjectShort == "SM" && e.Teacher!.Contains("Skoczylas")).WeekPattern;
    }

    [Fact]
    public async Task Triangle_week_override_is_applied_to_matching_source()
    {
        var flipped = await AddSourceAsync($"https://degra.test/{Guid.NewGuid():N}/isi5.pdf?id=1");
        var other = await AddSourceAsync($"https://degra.test/{Guid.NewGuid():N}/isi1.pdf?id=2");
        var pdf = Pdf("isi5.pdf");
        var site = new FakeSite { Files = { [flipped] = pdf, [other] = pdf } };
        var options = new ScheduleSyncOptions
        {
            TriangleWeekOverrides = { ["isi5"] = WeekPattern.WeekII },
        };

        await CreateService(site, new ManualTime(DateTimeOffset.UtcNow), options).SyncAllAsync(CancellationToken.None);

        Assert.Equal(WeekPattern.WeekII, await SkoczylasWeekAsync(fx, flipped));
        Assert.Equal(WeekPattern.WeekI, await SkoczylasWeekAsync(fx, other));    // "isi1" does not match "isi5"
    }

    [Fact]
    public async Task Changed_triangle_setting_reparses_unchanged_pdf()
    {
        var url = await AddSourceAsync(NewUrl());
        var site = new FakeSite { Files = { [url] = Pdf("isi5.pdf") } };
        var time = new ManualTime(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));
        await CreateService(site, time).SyncAllAsync(CancellationToken.None);

        // Same PDF, but the admin flipped the global setting and restarted the API
        time.Now = time.Now.AddHours(1);
        var flipped = new ScheduleSyncOptions { TopLeftTriangleWeek = WeekPattern.WeekII };
        await CreateService(site, time, flipped).SyncAllAsync(CancellationToken.None);

        Assert.Equal(WeekPattern.WeekII, await SkoczylasWeekAsync(fx, url));
        await using var db = fx.CreateContext();
        Assert.Equal(time.Now, (await db.Schedules.SingleAsync(s => s.SourceUrl == url)).UpdatedAt);
    }

    [Fact]
    public async Task Inactive_source_is_not_downloaded()
    {
        var inactive = await AddSourceAsync(NewUrl(), active: false);
        var site = new FakeSite { Files = { [inactive] = Pdf("isi5.pdf") } };

        await CreateService(site, new ManualTime(DateTimeOffset.UtcNow)).SyncAllAsync(CancellationToken.None);

        Assert.DoesNotContain(inactive, site.Requested);
        await using var db = fx.CreateContext();
        Assert.Null((await db.Schedules.SingleAsync(s => s.SourceUrl == inactive)).Data);
    }

    [Fact]
    public async Task Parsed_title_replaces_the_list_page_label()
    {
        var url = await AddSourceAsync(NewUrl());
        var site = new FakeSite { Files = { [url] = Pdf("isi5.pdf") } };

        await CreateService(site, new ManualTime(DateTimeOffset.UtcNow)).SyncAllAsync(CancellationToken.None);

        await using var db = fx.CreateContext();
        var row = await db.Schedules.SingleAsync(s => s.SourceUrl == url);
        Assert.Equal(row.Data!.Title, row.Title);
        Assert.Equal(("INF1", 5, true), (row.Program, row.SemesterNumber, row.IsActive));   // metadata kept
    }

    [Fact]
    public async Task First_round_after_startup_waits_for_source_discovery()
    {
        var url = await AddSourceAsync(NewUrl());
        var site = new FakeSite { Files = { [url] = Pdf("isi5.pdf") } };
        var gate = new SourceDiscoveryGate();
        var service = CreateService(site, new ManualTime(DateTimeOffset.UtcNow), new ScheduleSyncOptions(), gate);

        await service.StartAsync(CancellationToken.None);
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(500));
            Assert.Empty(site.Requested);                      // nothing downloaded before discovery finished

            gate.FirstRoundFinished();
            var deadline = DateTime.UtcNow.AddSeconds(30);
            while (!site.Requested.Contains(url) && DateTime.UtcNow < deadline)
                await Task.Delay(50);
            Assert.Contains(url, site.Requested);
        }
        finally
        {
            await service.StopAsync(CancellationToken.None);
        }
    }
}
