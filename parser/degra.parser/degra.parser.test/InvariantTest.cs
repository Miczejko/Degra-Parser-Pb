namespace degra.parser.test
{
   
    using degra.parser;
    public class InvariantTest
    {
        [Theory, MemberData(nameof(TestData.AllPdfs), MemberType = typeof(TestData))]
        public void ParsesWithoutWarnings(string file)
        {
            var schedule = PlanParser.Parse(TestData.PathOf(file));

            Assert.Empty(schedule.Warnings);
        }

        [Theory, MemberData(nameof(TestData.AllPdfs), MemberType = typeof(TestData))]
        public void NumberOfDays(string file)
        {
            var schedule = PlanParser.Parse(TestData.PathOf(file));

            Assert.Equal(5, schedule.Entries.Select(e => e.Day).Distinct().Count());
        }

        [Theory, MemberData(nameof(TestData.AllPdfs), MemberType = typeof(TestData))]
        public void ClassNamesDefined(string file)
        {
            var schedule = PlanParser.Parse(TestData.PathOf(file));

            Assert.DoesNotContain("Nieznane", schedule.Entries.Select(e => e.Subject));
            Assert.DoesNotContain(null, schedule.Entries.Select(e => e.Teacher));
        }
    }
}
