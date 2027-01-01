using degra_parser_api.Domain;

namespace api.UnitTests;

/// <summary>
/// The degra list page parser (<see cref="DiscoverUrls.ParsePdfUrls"/>, T1.6) on the saved page
/// <c>testData/degra-html/rozklad-st.html</c> and on small hand-written pages for the edge cases.
/// </summary>
public class DegraListPageParserTests
{
    private static readonly Uri PageUrl = new("https://degra.wi.pb.edu.pl/rozklady/rozklad.php?page=st");

    private static DiscoveryResult ParseSavedPage() =>
        DiscoverUrls.ParsePdfUrls(File.ReadAllText(Path.Combine("TestData", "degra-html", "rozklad-st.html")), PageUrl);

    private static DiscoveryResult Parse(string html) => DiscoverUrls.ParsePdfUrls(html, PageUrl);

    private static string FileOf(DiscoveredSource s) => Path.GetFileNameWithoutExtension(s.Path);

    // ---- Saved page ------------------------------------------------------------------

    [Fact]
    public void Saved_page_gives_every_schedule_with_program_code_and_semester()
    {
        var result = ParseSavedPage();

        Assert.Empty(result.Warnings);
        Assert.Equal(
        [
            "INF1 1 isi1", "INF1 3 isi3", "INF1 5 isi5", "INF1 7 isi7",
            "INF2 2 ms2iti", "INF2 2 ms2io", "INF2 2 ms2bips",
            "CYB1 1 iscyb1_2", "CYB1 1 iscyb1_1", "CYB1 1 iscyb1",
            "DS1 1 isds1", "DS1 3 isds3",
            "IE1 5 isie5", "IE1 7 isie7",
            "MS1 1 isms1", "MS1 3 isms3", "MS1 5 isms5", "MS1 7 isms7",
            "MS2 4 msms4",
        ], result.Sources.Select(s => $"{s.Program} {s.SemesterNo} {FileOf(s)}"));
    }

    [Fact]
    public void Saved_page_links_are_absolute_with_the_id_query()
    {
        var isi5 = ParseSavedPage().Sources.Single(s => FileOf(s) == "isi5");

        Assert.Equal("https://degra.wi.pb.edu.pl/rozklady/doc/isi5.pdf?id=2771249261289364575", isi5.PdfUrl.ToString());
        Assert.Equal("/rozklady/doc/isi5.pdf", isi5.Path);
        Assert.Equal(("stacjonarne", "informatyka"), (isi5.StudyMode, isi5.ProgramName));
    }

    [Fact]
    public void Saved_page_labels_have_no_update_date()
    {
        var sources = ParseSavedPage().Sources;

        Assert.Equal("Semestr V", sources.Single(s => FileOf(s) == "isi5").Label);
        Assert.Equal("Semestr II, spec. inżynieria oprogramowania", sources.Single(s => FileOf(s) == "ms2io").Label);
        Assert.Equal("Semestr I, rozkład obowiązujący od 08.12.2026", sources.Single(s => FileOf(s) == "iscyb1_2").Label);
    }

    [Fact]
    public void Saved_page_skips_links_that_are_not_schedules()
    {
        var files = ParseSavedPage().Sources.Select(FileOf).ToList();

        Assert.DoesNotContain(files, f => f.StartsWith("bib_"));   // library training, no "Semestr"
        Assert.DoesNotContain("e0", files);                        // Erasmus: not a "Studia …, kierunek …" section
        Assert.DoesNotContain(files, f => f.StartsWith("Zalacznik")); // calendar PDF under "Informacje ogólne"
    }

    // ---- Edge cases ------------------------------------------------------------------

    [Fact]
    public void Changed_page_structure_gives_no_sources_and_a_warning()
    {
        var result = Parse("<h2>Rozkłady</h2><table><tr><td><a href='./doc/isi5.pdf?id=1'>isi5</a></td></tr></table>");

        Assert.Empty(result.Sources);
        Assert.Contains(result.Warnings, w => w.Contains("structure"));
    }

    [Fact]
    public void Unknown_program_is_skipped_with_a_warning()
    {
        var result = Parse("""
            <h2>Studia stacjonarne, kierunek <i>robotyka</i></h2>
            <h3>Studia I stopnia inżynierskie</h3>
            <ul><li><a href="./doc/isr1.pdf?id=1">Semestr I (1/10/2026)</a></li></ul>
            <h2>Studia stacjonarne, kierunek <i>informatyka</i></h2>
            <h3>Studia I stopnia inżynierskie</h3>
            <ul><li><a href="./doc/isi1.pdf?id=2">Semestr I (1/10/2026)</a></li></ul>
            """);

        Assert.Equal(["isi1"], result.Sources.Select(FileOf));
        Assert.Contains(result.Warnings, w => w.Contains("robotyka"));
    }

    [Fact]
    public void Unknown_degree_heading_skips_its_links_with_a_warning()
    {
        var result = Parse("""
            <h2>Studia stacjonarne, kierunek <i>informatyka</i></h2>
            <h3>Kursy dokształcające</h3>
            <ul><li><a href="./doc/kurs.pdf?id=1">Semestr I (1/10/2026)</a></li></ul>
            <h3>Studia II stopnia magisterskie</h3>
            <ul><li><a href="./doc/ms2io.pdf?id=2">Semestr II (1/10/2026)</a></li></ul>
            """);

        Assert.Equal(["INF2 ms2io"], result.Sources.Select(s => $"{s.Program} {FileOf(s)}"));
        Assert.Contains(result.Warnings, w => w.Contains("Kursy dokształcające"));
    }

    [Fact]
    public void Commented_out_section_is_ignored()
    {
        var result = Parse("""
            <h2>Studia stacjonarne, kierunek <i>informatyka</i></h2>
            <h3>Studia I stopnia inżynierskie</h3>
            <ul><li><a href="./doc/isi1.pdf?id=1">Semestr I (1/10/2026)</a></li></ul>
            <!--
            <h3>Studia III stopnia doktoranckie</h3>
            <ul><li><a href="./doc/dr1.pdf?id=2">Semestr I (1/10/2026)</a></li></ul>
            -->
            """);

        Assert.Equal(["INF1 isi1"], result.Sources.Select(s => $"{s.Program} {FileOf(s)}"));
    }

    [Fact]
    public void Entities_and_extra_whitespace_in_a_link_are_decoded()
    {
        var result = Parse("""
            <h2>Studia stacjonarne, kierunek <i>informatyka</i></h2>
            <h3>Studia I stopnia inżynierskie</h3>
            <ul><li><a target="_blank" href="./doc/isi1.pdf?id=1&amp;v=2">
                Semestr  IV,&nbsp;spec. A &amp; B (1/10/2026)
            </a></li></ul>
            """);

        var source = Assert.Single(result.Sources);
        Assert.Equal(4, source.SemesterNo);
        Assert.Equal("Semestr IV, spec. A & B", source.Label);
        Assert.Equal("https://degra.wi.pb.edu.pl/rozklady/doc/isi1.pdf?id=1&v=2", source.PdfUrl.ToString());
    }

    [Theory]
    [InlineData("I", 1)]
    [InlineData("II", 2)]
    [InlineData("IV", 4)]
    [InlineData("IX", 9)]
    [InlineData("X", 10)]
    public void Roman_semester_numbers_are_read(string roman, int expected)
    {
        var result = Parse($"""
            <h2>Studia stacjonarne, kierunek <i>informatyka</i></h2>
            <h3>Studia I stopnia inżynierskie</h3>
            <ul><li><a href="./doc/isi.pdf?id=1">Semestr {roman} (1/10/2026)</a></li></ul>
            """);

        Assert.Equal(expected, Assert.Single(result.Sources).SemesterNo);
    }
}
