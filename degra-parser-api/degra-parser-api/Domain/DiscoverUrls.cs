using System.Net;
using System.Text.RegularExpressions;

namespace degra_parser_api.Domain;

public static class DiscoverUrls
{
    // Program name in the <h2> heading -> code prefix used in config ("informatyka" + "I stopnia" = "INF1").
    private static readonly Dictionary<string, string> ProgramPrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["informatyka"] = "INF",
        ["informatyka i ekonometria"] = "IE",
        ["matematyka stosowana"] = "MS",
        ["data science"] = "DS",
        ["cyberbezpieczeństwo"] = "CYB",
    };

    private static readonly Regex Comment = new(@"<!--.*?-->", RegexOptions.Singleline);

    // The page is a flat sequence: <h2> program, <h3> degree, <li><a> PDFs. Read the three in document order.
    private static readonly Regex Token = new(
        @"<h2\b[^>]*>(?<h2>.*?)</h2>" +
        @"|<h3\b[^>]*>(?<h3>.*?)</h3>" +
        @"|<a\b[^>]*?\bhref\s*=\s*[""'](?<href>[^""']+?\.pdf(?:\?[^""']*)?)[""'][^>]*>(?<text>.*?)</a>",
        RegexOptions.Singleline | RegexOptions.IgnoreCase);

    private static readonly Regex Tag = new(@"<[^>]+>");
    private static readonly Regex Whitespace = new(@"\s+");

    // "Studia stacjonarne, kierunek informatyka"
    private static readonly Regex ProgramHeading = new(
        @"^Studia\s+(?<mode>\S+),\s*kierunek\s+(?<program>.+)$", RegexOptions.IgnoreCase);

    // "Studia I stopnia inżynierskie", "Studia II stopnia magisterskie"
    private static readonly Regex DegreeHeading = new(@"\b(?<degree>I{1,3})\s+stopnia\b");

    // "Semestr V (7/12/2026)", "Semestr II, spec. ... (28/11/2026)"; other links ("Szkolenia biblioteczne") are skipped
    private static readonly Regex SemesterLink = new(@"^Semestr\s+(?<semester>[IVX]+)\b");

    // Trailing update date "(26/11/2026)"
    private static readonly Regex UpdateDate = new(@"\s*\(\d{1,2}/\d{1,2}/\d{4}\)$");

    /// <summary>
    /// Reads every schedule PDF from the degra list page (<c>rozklad.php?page=st</c>).
    /// Links outside a "Studia …, kierunek …" section (general info, Erasmus) and links without
    /// "Semestr N" are not schedules and are skipped. Filtering by configured programs is up to the caller.
    /// </summary>
    /// <param name="html">The page HTML.</param>
    /// <param name="pageUrl">URL the page was downloaded from; relative links ("./doc/isi1.pdf") resolve against it.</param>
    public static DiscoveryResult ParsePdfUrls(string html, Uri pageUrl)
    {
        var sources = new List<DiscoveredSource>();
        var warnings = new List<string>();

        string? studyMode = null, programName = null, prefix = null;
        int? degree = null;

        foreach (Match token in Token.Matches(Comment.Replace(html, "")))
        {
            if (token.Groups["h2"].Success)
            {
                var heading = ProgramHeading.Match(TextOf(token.Groups["h2"].Value));
                // A heading that is not a program section ("Informacje ogólne", "Erasmus Students") ends the previous one
                studyMode = heading.Success ? heading.Groups["mode"].Value : null;
                programName = heading.Success ? heading.Groups["program"].Value : null;
                prefix = programName is null ? null : ProgramPrefixes.GetValueOrDefault(programName);
                degree = null;

                if (programName is not null && prefix is null)
                    warnings.Add($"Unknown program \"{programName}\": its schedules are skipped");
            }
            else if (token.Groups["h3"].Success)
            {
                if (prefix is null) continue;
                var text = TextOf(token.Groups["h3"].Value);
                var match = DegreeHeading.Match(text);
                degree = match.Success ? match.Groups["degree"].Value.Length : null;

                if (degree is null)
                    warnings.Add($"Unknown degree heading \"{text}\" in program \"{programName}\"");
            }
            else if (prefix is not null && degree is not null)
            {
                var label = UpdateDate.Replace(TextOf(token.Groups["text"].Value), "");
                var semester = SemesterLink.Match(label);
                if (!semester.Success) continue;

                sources.Add(new DiscoveredSource(
                    new Uri(pageUrl, WebUtility.HtmlDecode(token.Groups["href"].Value)),
                    studyMode!, programName!, $"{prefix}{degree}",
                    RomanToInt(semester.Groups["semester"].Value), label));
            }
        }

        if (sources.Count == 0)
            warnings.Add("No schedule links found: the page structure may have changed");

        return new DiscoveryResult(sources, warnings);
    }

    // Inner HTML -> plain text: tags removed, entities decoded, whitespace collapsed
    private static string TextOf(string innerHtml) =>
        Whitespace.Replace(WebUtility.HtmlDecode(Tag.Replace(innerHtml, "")), " ").Trim();

    // "VII" -> 7
    private static int RomanToInt(string roman)
    {
        static int Value(char c) => c switch { 'I' => 1, 'V' => 5, 'X' => 10, _ => 0 };
        var total = 0;
        for (var i = 0; i < roman.Length; i++)
        {
            var value = Value(roman[i]);
            total += i + 1 < roman.Length && value < Value(roman[i + 1]) ? -value : value;
        }
        return total;
    }
}

/// <summary>One schedule PDF from the degra list page, with the section it is listed under.</summary>
/// <param name="PdfUrl">Absolute URL, including the <c>?id=</c> query.</param>
/// <param name="StudyMode">From the section heading, e.g. "stacjonarne".</param>
/// <param name="ProgramName">From the section heading, e.g. "informatyka".</param>
/// <param name="Program">Program code as in <c>ScheduleSync:Programs</c>: prefix + degree, e.g. "INF1", "MS2".</param>
/// <param name="SemesterNo">Semester from the link text ("Semestr V" = 5).</param>
/// <param name="Label">Link text without the update date, e.g. "Semestr II, spec. inżynieria oprogramowania".</param>
public record DiscoveredSource(
    Uri PdfUrl, string StudyMode, string ProgramName, string Program, int SemesterNo, string Label)
{
    /// <summary>"/rozklady/doc/isi1.pdf": the URL without the query, which changes when the PDF is re-uploaded.</summary>
    public string Path => PdfUrl.AbsolutePath;
}

/// <summary>Result of parsing the list page. Warnings mean the page did not look as expected (NFR-EXT-03).</summary>
public record DiscoveryResult(IReadOnlyList<DiscoveredSource> Sources, IReadOnlyList<string> Warnings);