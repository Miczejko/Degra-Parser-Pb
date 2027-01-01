using System.Net;
using System.Text;
using degra_parser_api.Data;
using degra_parser_api.Models;
using degra_parser_api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

/// <summary>
/// One discovery round against a fake degra list page: new sources are added, vanished ones become inactive,
/// and a page that cannot be read leaves the rows as they were (T1.6, NFR-EXT-03).
/// Discovery looks at every row, so this class has its own database (IClassFixture) and each test its own paths.
/// </summary>
public class SourceDiscoveryServiceTests(PostgresFixture fx) : IClassFixture<PostgresFixture>
{
    private const string ListPage = "https://degra.test/rozklady/rozklad.php?page=st";

    // Fake degra: serves Html at the list page URL, or an error status when Html is null
    private sealed class FakeListPage : HttpMessageHandler
    {
        public string? Html { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(Html is not null && request.RequestUri!.ToString() == ListPage
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Html, Encoding.UTF8, "text/html") }
                : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
    }

    private sealed class FakeHttpFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class ManualTime(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = start;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly ManualTime _time = new(new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero));

    // A file name prefix unique to the test, so rows of other tests in this class don't match
    private readonly string _p = Guid.NewGuid().ToString("N")[..8];

    private SourceDiscoveryService CreateService(FakeListPage page, params string[] programs) =>
        CreateService(page, new SourceDiscoveryGate(), programs);

    private SourceDiscoveryService CreateService(FakeListPage page, SourceDiscoveryGate gate, params string[] programs)
    {
        var services = new ServiceCollection()
            .AddDbContext<AppDbContext>(o => o.UseNpgsql(fx.ConnectionString))
            .BuildServiceProvider();
        var options = new ScheduleSyncOptions { ListPageUrl = ListPage };
        if (programs.Length > 0) options.Programs = programs;

        return new SourceDiscoveryService(
            services.GetRequiredService<IServiceScopeFactory>(),
            new FakeHttpFactory(page),
            _time,
            Options.Create(options),
            gate,
            NullLogger<SourceDiscoveryService>.Instance);
    }

    // The list page structure as on degra: <h2> program, <h3> degree, <li><a> PDFs
    private static string Page(params (string Program, string Degree, string Link)[] sections)
    {
        var html = new StringBuilder("<h2>Informacje ogólne</h2>");
        foreach (var group in sections.GroupBy(s => (s.Program, s.Degree)))
        {
            html.Append($"<h2>Studia stacjonarne, kierunek <i>{group.Key.Program}</i></h2>");
            html.Append($"<h3>Studia {group.Key.Degree} stopnia</h3><ul>");
            foreach (var s in group) html.Append($"<li>{s.Link}</li>");
            html.Append("</ul>");
        }
        return html.ToString();
    }

    private string Link(string file, string id, string text) =>
        $"""<a href="./doc/{_p}{file}.pdf?id={id}" target="_blank">{text} (26/11/2026)</a>""";

    private string Url(string file, string id) => $"https://degra.test/rozklady/doc/{_p}{file}.pdf?id={id}";

    private async Task<Schedule?> RowAsync(string file)
    {
        await using var db = fx.CreateContext();
        var path = $"/rozklady/doc/{_p}{file}.pdf";
        return (await db.Schedules.AsNoTracking().ToListAsync())
            .SingleOrDefault(s => new Uri(s.SourceUrl).AbsolutePath == path);
    }

    [Fact]
    public async Task New_source_is_added_with_metadata_and_without_data()
    {
        var page = new FakeListPage
        {
            Html = Page(("informatyka", "I", Link("isi5", "1", "Semestr V")),
                        ("informatyka", "II", Link("ms2io", "2", "Semestr II, spec. inżynieria oprogramowania")))
        };

        var saved = await CreateService(page).DiscoverAllAsync(CancellationToken.None);

        Assert.Equal(2, saved!.Count);
        var row = (await RowAsync("isi5"))!;
        Assert.Equal(Url("isi5", "1"), row.SourceUrl);
        Assert.Equal(("stacjonarne", "INF1", 5), (row.StudyMode, row.Program, row.SemesterNumber));
        Assert.True(row.IsActive);
        Assert.Null(row.Data);                 // the sync downloads it
        Assert.Equal("", row.ContentHash);
        Assert.Equal("Semestr V", row.Title);
        Assert.Equal("INF2", (await RowAsync("ms2io"))!.Program);
    }

    [Fact]
    public async Task Programs_not_in_config_are_not_added()
    {
        var page = new FakeListPage
        {
            Html = Page(("informatyka", "I", Link("isi1", "1", "Semestr I")),
                        ("matematyka stosowana", "I", Link("isms1", "2", "Semestr I")))
        };

        await CreateService(page, "INF1").DiscoverAllAsync(CancellationToken.None);

        Assert.NotNull(await RowAsync("isi1"));
        Assert.Null(await RowAsync("isms1"));
    }

    [Fact]
    public async Task Vanished_source_is_marked_inactive_and_comes_back_when_listed_again()
    {
        var page = new FakeListPage
        {
            Html = Page(("informatyka", "I", Link("isi1", "1", "Semestr I")),
                        ("informatyka", "I", Link("isi3", "2", "Semestr III")))
        };
        var service = CreateService(page);
        await service.DiscoverAllAsync(CancellationToken.None);

        page.Html = Page(("informatyka", "I", Link("isi1", "1", "Semestr I")));
        await service.DiscoverAllAsync(CancellationToken.None);
        Assert.True((await RowAsync("isi1"))!.IsActive);
        Assert.False((await RowAsync("isi3"))!.IsActive);

        page.Html = Page(("informatyka", "I", Link("isi1", "1", "Semestr I")),
                         ("informatyka", "I", Link("isi3", "2", "Semestr III")));
        await service.DiscoverAllAsync(CancellationToken.None);
        Assert.True((await RowAsync("isi3"))!.IsActive);
    }

    [Fact]
    public async Task New_id_in_the_url_updates_the_same_row_and_keeps_its_data()
    {
        var page = new FakeListPage { Html = Page(("informatyka", "I", Link("isi5", "1", "Semestr V"))) };
        var service = CreateService(page);
        await service.DiscoverAllAsync(CancellationToken.None);

        // The sync has downloaded it in the meantime
        var id = (await RowAsync("isi5"))!.Id;
        await using (var db = fx.CreateContext())
        {
            var row = await db.Schedules.SingleAsync(s => s.Id == id);
            row.Data = new degra.parser.Schedule("ISI 5", null, [], [], [], []);
            row.ContentHash = "ABC";
            await db.SaveChangesAsync();
        }

        page.Html = Page(("informatyka", "I", Link("isi5", "999", "Semestr V")));
        await service.DiscoverAllAsync(CancellationToken.None);

        var after = (await RowAsync("isi5"))!;
        Assert.Equal(id, after.Id);
        Assert.Equal(Url("isi5", "999"), after.SourceUrl);
        Assert.Equal("ABC", after.ContentHash);    // the sync decides from the hash whether to re-parse
        Assert.Equal("ISI 5", after.Data!.Title);
    }

    [Theory]
    [InlineData(null)]                                    // degra down / error status
    [InlineData("<h2>Nowy wygląd strony</h2><p>…</p>")]   // page structure changed: no schedule found
    public async Task Unreadable_page_leaves_the_rows_as_they_were(string? brokenHtml)
    {
        var page = new FakeListPage { Html = Page(("informatyka", "I", Link("isi7", "1", "Semestr VII"))) };
        var service = CreateService(page);
        await service.DiscoverAllAsync(CancellationToken.None);

        page.Html = brokenHtml;
        var saved = await service.DiscoverAllAsync(CancellationToken.None);

        Assert.Null(saved);
        Assert.True((await RowAsync("isi7"))!.IsActive);
    }

    [Theory]
    [InlineData(true)]     // page read and sources saved
    [InlineData(false)]    // degra down: the sync must still start
    public async Task First_round_opens_the_gate_for_the_sync(bool pageAvailable)
    {
        var page = new FakeListPage { Html = pageAvailable ? Page(("informatyka", "I", Link("isi1", "1", "Semestr I"))) : null };
        var gate = new SourceDiscoveryGate();
        var service = CreateService(page, gate);

        await service.StartAsync(CancellationToken.None);
        try
        {
            Assert.True(await gate.WaitForFirstRoundAsync(TimeSpan.FromSeconds(30), TimeProvider.System, CancellationToken.None));
        }
        finally
        {
            await service.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Gate_gives_up_after_the_timeout()
    {
        var gate = new SourceDiscoveryGate();    // discovery never finishes

        Assert.False(await gate.WaitForFirstRoundAsync(TimeSpan.FromMilliseconds(50), TimeProvider.System, CancellationToken.None));
    }
}
