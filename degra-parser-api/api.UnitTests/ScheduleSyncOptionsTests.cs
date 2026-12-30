using degra.parser;
using degra_parser_api.Services;
using Microsoft.Extensions.Configuration;

namespace api.UnitTests;

public class ScheduleSyncOptionsTests
{
    private const string Isi5Url = "https://degra.wi.pb.edu.pl/rozklady/doc/isi5.pdf?id=554250771779460795";

    [Fact]
    public void Defaults_are_used_when_section_is_missing()
    {
        var options = new ScheduleSyncOptions();

        Assert.Equal("ScheduleSync", ScheduleSyncOptions.SectionName);
        Assert.Equal(15, options.IntervalMinutes);
        Assert.Equal(["INF1", "INF2"], options.ProgramsToSync);
        Assert.Equal(WeekPattern.WeekI, options.TopLeftTriangleWeek);
        Assert.Empty(options.TriangleWeekOverrides);
    }

    [Fact]
    public void Without_overrides_the_global_setting_is_used()
    {
        var options = new ScheduleSyncOptions { TopLeftTriangleWeek = WeekPattern.WeekII };

        Assert.Equal(WeekPattern.WeekII, options.ParseOptionsFor(Isi5Url).TopLeftTriangleWeek);
    }

    [Theory]
    [InlineData("isi", WeekPattern.WeekII)]     // prefix: all isi*.pdf
    [InlineData("isi5", WeekPattern.WeekII)]    // exactly this schedule
    [InlineData("ISI5", WeekPattern.WeekII)]    // case does not matter
    [InlineData("isi1", WeekPattern.WeekI)]     // other schedule: global setting
    [InlineData("inf", WeekPattern.WeekI)]
    public void Override_matches_the_start_of_the_pdf_file_name(string key, WeekPattern expected)
    {
        var options = new ScheduleSyncOptions { TriangleWeekOverrides = { [key] = WeekPattern.WeekII } };

        Assert.Equal(expected, options.ParseOptionsFor(Isi5Url).TopLeftTriangleWeek);
    }

    [Fact]
    public void Longest_matching_override_wins()
    {
        var options = new ScheduleSyncOptions
        {
            TriangleWeekOverrides = { ["isi"] = WeekPattern.WeekII, ["isi5"] = WeekPattern.WeekI },
        };

        Assert.Equal(WeekPattern.WeekI, options.ParseOptionsFor(Isi5Url).TopLeftTriangleWeek);
        Assert.Equal(WeekPattern.WeekII,
            options.ParseOptionsFor("https://degra.wi.pb.edu.pl/rozklady/doc/isi3.pdf").TopLeftTriangleWeek);
    }

    [Fact]
    public void Override_does_not_match_the_host_or_query()
    {
        var options = new ScheduleSyncOptions { TriangleWeekOverrides = { ["degra"] = WeekPattern.WeekII } };

        Assert.Equal(WeekPattern.WeekI, options.ParseOptionsFor(Isi5Url).TopLeftTriangleWeek);
    }

    [Fact]
    public void Settings_bind_from_configuration()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ScheduleSync:TopLeftTriangleWeek"] = "WeekII",
                ["ScheduleSync:TriangleWeekOverrides:isi5"] = "WeekI",
            })
            .Build();

        var options = config.GetSection(ScheduleSyncOptions.SectionName).Get<ScheduleSyncOptions>()!;

        Assert.Equal(WeekPattern.WeekII, options.TopLeftTriangleWeek);
        Assert.Equal(WeekPattern.WeekI, options.TriangleWeekOverrides["isi5"]);
    }

    [Fact]
    public void Valid_settings_pass_validation()
    {
        var options = new ScheduleSyncOptions { TriangleWeekOverrides = { ["isi5"] = WeekPattern.WeekII } };

        Assert.True(new ScheduleSyncOptionsValidator().Validate(null, options).Succeeded);
    }

    [Fact]
    public void Every_is_rejected_as_triangle_week()
    {
        var options = new ScheduleSyncOptions
        {
            TopLeftTriangleWeek = WeekPattern.Every,
            TriangleWeekOverrides = { ["isi5"] = WeekPattern.Every },
        };

        var result = new ScheduleSyncOptionsValidator().Validate(null, options);

        Assert.True(result.Failed);
        Assert.Equal(2, result.Failures!.Count());
        Assert.Contains(result.Failures!, f => f.Contains("TriangleWeekOverrides:isi5"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("rozklad.php?page=st")]
    [InlineData("ftp://degra.wi.pb.edu.pl/rozklady/rozklad.php?page=st")]
    public void List_page_url_must_be_absolute_http(string url)
    {
        var options = new ScheduleSyncOptions { ListPageUrl = url };

        var result = new ScheduleSyncOptionsValidator().Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains(result.Failures!, f => f.Contains("ListPageUrl"));
    }

    [Fact]
    public void Blank_program_is_rejected()
    {
        var options = new ScheduleSyncOptions { Programs = ["INF1", " "] };

        var result = new ScheduleSyncOptionsValidator().Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains(result.Failures!, f => f.Contains("Programs"));
    }

    [Fact]
    public void Without_programs_in_config_the_default_ones_are_synced()
    {
        var options = new ConfigurationBuilder().Build()
            .GetSection(ScheduleSyncOptions.SectionName).Get<ScheduleSyncOptions>() ?? new ScheduleSyncOptions();

        Assert.Equal(["INF1", "INF2"], options.ProgramsToSync);
    }

    [Fact]
    public void Programs_from_config_replace_the_default()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ScheduleSync:Programs:0"] = "MS1" })
            .Build();

        var options = config.GetSection(ScheduleSyncOptions.SectionName).Get<ScheduleSyncOptions>()!;

        Assert.Equal(["MS1"], options.ProgramsToSync);
    }

    [Fact]
    public void Empty_override_key_is_rejected()
    {
        var options = new ScheduleSyncOptions { TriangleWeekOverrides = { [" "] = WeekPattern.WeekII } };

        Assert.True(new ScheduleSyncOptionsValidator().Validate(null, options).Failed);
    }
}
