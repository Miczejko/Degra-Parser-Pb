using degra_parser_api.Services;

namespace api.UnitTests;

public class ScheduleSyncOptionsTests
{
    [Fact]
    public void Defaults_are_used_when_section_is_missing()
    {
        var options = new ScheduleSyncOptions();

        Assert.Equal("ScheduleSync", ScheduleSyncOptions.SectionName);
        Assert.Equal(60, options.IntervalMinutes);
        Assert.Empty(options.Urls);
    }
}
