using degra.parser;
using degra_parser_api.Domain;

namespace api.UnitTests;

public class ScheduleValidatorTests
{
    private static ClassEntry Class(int number) => new(
        DayOfWeek.Monday, "08:30", "10:00", $"Przedmiot {number}", null, "Wykład", "WA-1", "Kowalski", "W 1",
        WeekPattern.Every);

    private static Schedule Plan(IEnumerable<ClassEntry> entries) => new("Plan", null, [], [], entries.ToList(), []);

    private static Schedule Plan(int from, int count) => Plan(Enumerable.Range(from, count).Select(Class));

    [Fact]
    public void No_classes_is_rejected_with_and_without_a_previous_version()
    {
        Assert.NotNull(ScheduleValidator.RejectionReason(Plan([]), null));
        Assert.NotNull(ScheduleValidator.RejectionReason(Plan([]), Plan(0, 10)));
    }

    [Fact]
    public void Without_a_previous_version_any_classes_are_accepted()
    {
        Assert.Null(ScheduleValidator.RejectionReason(Plan(0, 1), null));
    }

    [Theory]
    [InlineData(10, 0, true)]
    [InlineData(10, 3, true)]      // exactly 30%
    [InlineData(10, 4, false)]
    [InlineData(100, 30, true)]
    [InlineData(100, 31, false)]
    [InlineData(10, 10, false)]
    public void More_than_30_percent_missing_is_rejected(int oldCount, int missing, bool accepted)
    {
        // The same number of classes, but the first ones are replaced by new ones: only disappearing counts
        var reason = ScheduleValidator.RejectionReason(Plan(missing, oldCount), Plan(0, oldCount));

        Assert.Equal(accepted, reason is null);
    }

    [Fact]
    public void Reason_says_how_many_classes_disappeared()
    {
        var reason = ScheduleValidator.RejectionReason(Plan(4, 6), Plan(0, 10));

        Assert.Equal("4 of 10 classes disappeared (more than 30%)", reason);
    }

    [Fact]
    public void Repeated_class_counts_once()
    {
        // 10 entries but 4 classes: one of them, held 7 times, is gone (25% of classes, 70% of entries)
        var old = Plan(Enumerable.Repeat(Class(0), 7).Concat([Class(1), Class(2), Class(3)]));

        Assert.Null(ScheduleValidator.RejectionReason(Plan(1, 3), old));
    }

    [Fact]
    public void New_day_time_room_teacher_or_week_is_not_a_missing_class()
    {
        var old = Plan(0, 10);
        var moved = Plan(old.Entries.Select(e => e with
        {
            Day = DayOfWeek.Friday, Start = "12:00", End = "13:30", Room = "WA-2", Teacher = "Nowak",
            WeekPattern = WeekPattern.WeekI,
        }));

        Assert.Null(ScheduleValidator.RejectionReason(moved, old));
    }

    [Fact]
    public void Previous_version_without_classes_does_not_block_the_new_one()
    {
        Assert.Null(ScheduleValidator.RejectionReason(Plan(0, 10), Plan([])));
    }
}
