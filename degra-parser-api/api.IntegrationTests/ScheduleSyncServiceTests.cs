using System.Collections.Concurrent;
using System.Net;
using degra.parser;
using degra_parser_api.Data;
using degra_parser_api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using Xunit;

public class ScheduleSyncServiceTests(PostgresFixture fx) : IClassFixture<PostgresFixture>
{
    // ---- Test doubles --------------------------------------------------------------

    // Fake "degra website": url -> PDF bytes (or an error status when the url is unknown)
    private sealed class FakeSite : HttpMessageHandler
    {
        public Dictionary<string, byte[]> Files { get; } = new();
        public ConcurrentQueue<string> Requested { get; } = new();   // read while the service runs
        public Action? OnRequest { get; init; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var url = request.RequestUri!.ToString();
            Requested.Enqueue(url);
            OnRequest?.Invoke();
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(Files.TryGetValue(url, out var bytes)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) }
                : new HttpResponseMessage(HttpStatusCode.InternalServerError));
        }
    }

    private sealed class FakeHttpFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    // Clock we can move by hand, so timestamp assertions are deterministic
    private sealed class ManualTime(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = start;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class ListLogger : ILogger<ScheduleSyncService>
    {
        public ConcurrentQueue<(LogLevel Level, string Text)> Entries { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Entries.Enqueue((logLevel, formatter(state, exception)));
    }

    private readonly ListLogger _log = new();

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
            Id = Guid.NewGuid(), SourceUrl = url, Title = "Semestr V",
            Program = "INF1", SemesterNumber = 5, IsActive = active,
        });
        await db.SaveChangesAsync();
        return url;
    }

    // A PDF the parser reads without an error but finds no class in: one time slot, no blocks
    private static byte[] PdfWithoutClasses()
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        builder.AddPage(PageSize.A4).AddText("8:30-9:15", 10, new PdfPoint(50, 700), font);
        return builder.Build();
    }

    // Replaces the stored version, as if it came from an older PDF. Returns what is stored now.
    private async Task<degra_parser_api.Models.Schedule> StoreOldVersionAsync(
        string url, Func<List<ClassEntry>, IEnumerable<ClassEntry>> change, string hash = "OLD")
    {
        await using var db = fx.CreateContext();
        var row = await db.Schedules.SingleAsync(s => s.SourceUrl == url);
        row.Data = row.Data! with { Entries = change(row.Data.Entries).ToList() };
        row.ContentHash = hash;
        await db.SaveChangesAsync();
        return row;
    }

    // As many extra classes as there are now: in the next version half of the old ones "disappear"
    private static IEnumerable<ClassEntry> WithAsManyOthers(List<ClassEntry> entries) =>
        entries.Concat(entries.Select(e => e with { Subject = "Dawny: " + e.Subject }));

    private async Task AssertRejectedAsync(degra_parser_api.Models.Schedule before, string reason)
    {
        await using var db = fx.CreateContext();
        var row = await db.Schedules.SingleAsync(s => s.Id == before.Id);
        Assert.Contains(reason, row.LastError);
        Assert.Equal(before.ContentHash, row.ContentHash);       // so the next round tries again
        Assert.Equal(before.Data!.Entries, row.Data!.Entries);
        Assert.Equal((before.SyncedAt, before.CheckedAt), (row.SyncedAt, row.CheckedAt));
        Assert.Contains(_log.Entries, e =>
            e.Level == LogLevel.Warning && e.Text.Contains(before.SourceUrl) && e.Text.Contains(reason));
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
            _log);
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
        Assert.Equal(time.Now, row.SyncedAt);
        Assert.Equal(time.Now, row.CheckedAt);
        Assert.Null(row.LastError);
        Assert.NotEmpty(row.Data!.Entries);
    }

    [Fact]
    public async Task Unchanged_pdf_only_moves_CheckedAt()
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
        Assert.Equal(firstUpdate, row.SyncedAt);     // not rewritten
        Assert.Equal(time.Now, row.CheckedAt);
    }

    [Fact]
    public async Task Changed_pdf_updates_the_same_row()
    {
        var url = await AddSourceAsync(NewUrl());
        var site = new FakeSite { Files = { [url] = Pdf("isi5.pdf") } };
        var time = new ManualTime(new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero));
        var service = CreateService(site, time);

        await service.SyncAllAsync(CancellationToken.None);
        // The stored version came from an older PDF: one class less, and the first one in another room
        var old = await StoreOldVersionAsync(url, e => e.Skip(1).SkipLast(1).Prepend(e[0] with { Room = "stara" }));
        time.Now = time.Now.AddHours(1);
        await service.SyncAllAsync(CancellationToken.None);

        await using var read = fx.CreateContext();
        var row = Assert.Single(await read.Schedules.Where(s => s.SourceUrl == url).ToListAsync());

        Assert.Equal(old.Id, row.Id);                // upsert, not a second row
        Assert.Equal(Hash(Pdf("isi5.pdf")), row.ContentHash);
        Assert.Equal(old.Data!.Entries.Count + 1, row.Data!.Entries.Count);
        Assert.NotEqual("stara", row.Data.Entries[0].Room);
        Assert.Equal(time.Now, row.SyncedAt);
        Assert.Equal(time.Now, row.CheckedAt);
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
        var brokenRow = await db.Schedules.SingleAsync(s => s.SourceUrl == broken);
        Assert.Null(brokenRow.Data);                 // stays not downloaded
        Assert.Null(brokenRow.SyncedAt);
        Assert.Null(brokenRow.CheckedAt);
        Assert.Contains("500", brokenRow.LastError);

        var goodRow = await db.Schedules.SingleAsync(s => s.SourceUrl == good);
        Assert.NotNull(goodRow.Data);
        Assert.Null(goodRow.LastError);
    }

    [Theory]
    [InlineData(false)]    // download fails (HTTP 500)
    [InlineData(true)]     // downloaded, but it is not a PDF: parsing fails
    public async Task Failed_sync_keeps_old_data_and_times_until_the_next_success(bool notAPdf)
    {
        var url = await AddSourceAsync(NewUrl());
        var pdf = Pdf("isi5.pdf");
        var site = new FakeSite { Files = { [url] = pdf } };
        var time = new ManualTime(new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero));
        var service = CreateService(site, time);
        await service.SyncAllAsync(CancellationToken.None);
        var firstSync = time.Now;

        if (notAPdf) site.Files[url] = "<html>maintenance</html>"u8.ToArray();
        else site.Files.Remove(url);
        time.Now = firstSync.AddHours(1);
        await service.SyncAllAsync(CancellationToken.None);

        await using (var db = fx.CreateContext())
        {
            var failed = await db.Schedules.SingleAsync(s => s.SourceUrl == url);
            Assert.False(string.IsNullOrEmpty(failed.LastError));
            Assert.Equal((firstSync, firstSync), (failed.SyncedAt, failed.CheckedAt));
            Assert.Equal(Hash(pdf), failed.ContentHash);
            Assert.NotEmpty(failed.Data!.Entries);
        }

        site.Files[url] = pdf;                       // degra works again, with the same PDF
        time.Now = firstSync.AddHours(2);
        await service.SyncAllAsync(CancellationToken.None);

        await using var read = fx.CreateContext();
        var row = await read.Schedules.SingleAsync(s => s.SourceUrl == url);
        Assert.Null(row.LastError);
        Assert.Equal((firstSync, time.Now), (row.SyncedAt, row.CheckedAt));
    }

    // ---- Rejected versions (FR-SYN-03) ----------------------------------------------

    private static readonly DateTimeOffset Start = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    // A source synced at `syncedAt` from isi5.pdf, with the fake site, clock and service to run more rounds
    private async Task<(string Url, FakeSite Site, ManualTime Time, ScheduleSyncService Service)> SyncedSourceAsync(
        DateTimeOffset syncedAt)
    {
        var url = await AddSourceAsync(NewUrl());
        var site = new FakeSite { Files = { [url] = Pdf("isi5.pdf") } };
        var time = new ManualTime(syncedAt);
        var service = CreateService(site, time);
        await service.SyncAllAsync(CancellationToken.None);
        return (url, site, time, service);
    }

    [Fact]
    public async Task Parser_exception_rejects_the_version()
    {
        var (url, site, time, service) = await SyncedSourceAsync(Start);
        var before = await StoreOldVersionAsync(url, e => e);

        site.Files[url] = "not a PDF"u8.ToArray();
        time.Now = Start.AddHours(1);
        await service.SyncAllAsync(CancellationToken.None);

        await AssertRejectedAsync(before, "Parser failed");
    }

    [Fact]
    public async Task Version_without_classes_is_rejected()
    {
        var (url, site, time, service) = await SyncedSourceAsync(Start);
        var before = await StoreOldVersionAsync(url, e => e);

        site.Files[url] = PdfWithoutClasses();
        time.Now = Start.AddHours(1);
        await service.SyncAllAsync(CancellationToken.None);

        await AssertRejectedAsync(before, "No classes found");
    }

    [Fact]
    public async Task Version_without_half_of_the_classes_is_rejected_and_a_good_one_is_accepted_later()
    {
        var (url, _, time, service) = await SyncedSourceAsync(Start);
        var before = await StoreOldVersionAsync(url, WithAsManyOthers);

        time.Now = Start.AddHours(1);
        await service.SyncAllAsync(CancellationToken.None);
        await AssertRejectedAsync(before, "classes disappeared");

        // The next version is close to the stored one again
        await StoreOldVersionAsync(url, e => e.Where(c => !c.Subject.StartsWith("Dawny: ")));
        time.Now = Start.AddHours(2);
        await service.SyncAllAsync(CancellationToken.None);

        await using var db = fx.CreateContext();
        var row = await db.Schedules.SingleAsync(s => s.SourceUrl == url);
        Assert.Null(row.LastError);
        Assert.Equal(Hash(Pdf("isi5.pdf")), row.ContentHash);
        Assert.Equal((time.Now, time.Now), (row.SyncedAt, row.CheckedAt));
    }

    [Fact]
    public async Task Cleared_hash_accepts_a_very_different_version()
    {
        var (url, _, time, service) = await SyncedSourceAsync(Start);
        await StoreOldVersionAsync(url, WithAsManyOthers, hash: "");

        time.Now = Start.AddHours(1);
        await service.SyncAllAsync(CancellationToken.None);

        await using var db = fx.CreateContext();
        var row = await db.Schedules.SingleAsync(s => s.SourceUrl == url);
        Assert.Null(row.LastError);
        Assert.Equal(time.Now, row.SyncedAt);
    }

    [Fact]
    public async Task Very_different_version_is_accepted_once_a_new_semester_starts()
    {
        // Far from the dates in the other tests, which share the database
        await using (var db = fx.CreateContext())
        {
            db.Semesters.Add(new degra_parser_api.Models.Semester
            {
                Id = "sync-test", StartsOn = new DateOnly(2031, 3, 1), EndsOn = new DateOnly(2031, 6, 30),
            });
            await db.SaveChangesAsync();
        }
        var (url, _, time, service) = await SyncedSourceAsync(new DateTimeOffset(2031, 2, 10, 12, 0, 0, TimeSpan.Zero));
        var before = await StoreOldVersionAsync(url, WithAsManyOthers);

        time.Now = new DateTimeOffset(2031, 2, 28, 22, 30, 0, TimeSpan.Zero);    // 23:30 in Warsaw: not started yet
        await service.SyncAllAsync(CancellationToken.None);
        await AssertRejectedAsync(before, "classes disappeared");

        time.Now = new DateTimeOffset(2031, 2, 28, 23, 30, 0, TimeSpan.Zero);    // 00:30 on 1 March in Warsaw
        await service.SyncAllAsync(CancellationToken.None);
        await using (var db = fx.CreateContext())
        {
            var row = await db.Schedules.SingleAsync(s => s.SourceUrl == url);
            Assert.Null(row.LastError);
            Assert.Equal(time.Now, row.SyncedAt);
        }

        // Only the first change is let through: later in the semester the versions are compared again
        before = await StoreOldVersionAsync(url, WithAsManyOthers);
        time.Now = time.Now.AddDays(10);
        await service.SyncAllAsync(CancellationToken.None);
        await AssertRejectedAsync(before, "classes disappeared");
    }

    [Fact]
    public async Task Shutdown_during_a_download_is_not_saved_as_an_error()
    {
        var url = await AddSourceAsync(NewUrl());
        using var cts = new CancellationTokenSource();
        var site = new FakeSite { OnRequest = cts.Cancel };
        var service = CreateService(site, new ManualTime(DateTimeOffset.UtcNow));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.SyncAllAsync(cts.Token));

        await using var db = fx.CreateContext();
        Assert.Null((await db.Schedules.SingleAsync(s => s.SourceUrl == url)).LastError);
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
        Assert.Equal(time.Now, (await db.Schedules.SingleAsync(s => s.SourceUrl == url)).SyncedAt);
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
