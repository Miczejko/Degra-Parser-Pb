namespace degra.parser.test
{
    using System.Text.Json;
    using degra.parser;

    public class DayOfWeekTest
    {
        [Theory]
        [InlineData(0, DayOfWeek.Monday)]
        [InlineData(1, DayOfWeek.Tuesday)]
        [InlineData(4, DayOfWeek.Friday)]
        [InlineData(5, DayOfWeek.Saturday)]
        [InlineData(6, DayOfWeek.Sunday)]
        public void ColumnIndexMapsToDayOfWeek(int columnIndex, DayOfWeek expected)
        {
            Assert.Equal(expected, PlanParser.ToDayOfWeek(columnIndex));
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(7)]
        public void ColumnIndexOutsideWeekIsRejected(int columnIndex)
        {
            Assert.Null(PlanParser.ToDayOfWeek(columnIndex));
        }

        [Fact]
        public void DayIsSerializedAsEnglishName()
        {
            var entry = new ClassEntry(DayOfWeek.Wednesday, "08:30", "10:00", "Subject", null, "Wykład",
                null, null, null, WeekPattern.Every);

            var json = JsonSerializer.Serialize(entry);
            Assert.Contains("\"Day\":\"Wednesday\"", json);

            var back = JsonSerializer.Deserialize<ClassEntry>(json);
            Assert.Equal(DayOfWeek.Wednesday, back!.Day);
        }
    }
}
