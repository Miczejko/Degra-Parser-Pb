namespace degra.parser.test
{
    using System.Text.Json;
    using degra.parser;

    /// <summary>
    /// Week pattern of a class (FR-SYN-04). In the PDF a cell split by a diagonal into two triangles holds a class
    /// for each week type; a cell with one filled triangle has a class in one week type only.
    /// Real examples: isi5.pdf (split and single triangles, lectures W 1-3), isi1.pdf (single triangle) and
    /// isi3.pdf (lab groups alternating weeks); isi7.pdf has no triangles.
    /// </summary>
    public class WeekPatternTest
    {
        private const string Isi5 = "isi5.pdf";
        private static readonly string[] LectureGroups = ["W 1", "W 2", "W 3"];

        private static List<ClassEntry> Parse(ParseOptions? options = null) =>
            PlanParser.Parse(TestData.PathOf(Isi5), options).Entries;

        private static ParseOptions Flipped => new() { TopLeftTriangleWeek = WeekPattern.WeekII };

        [Fact]
        public void SplitCellGivesOneEntryPerWeek()
        {
            // "Systemy mobilne": top-left triangle Skoczylas, bottom-right triangle Kużelewska, same time
            var entries = Parse().Where(e => e.SubjectShort == "SM").ToList();

            foreach (var group in LectureGroups)
            {
                var inGroup = entries.Where(e => e.Group == group).ToList();
                Assert.Equal(2, inGroup.Count);
                Assert.Equal("dr inż. Marcin Skoczylas", Assert.Single(inGroup, e => e.WeekPattern == WeekPattern.WeekI).Teacher);
                Assert.Equal("dr inż. Urszula Kużelewska", Assert.Single(inGroup, e => e.WeekPattern == WeekPattern.WeekII).Teacher);
            }
        }

        [Fact]
        public void AlternatingEntriesDifferOnlyByWeekAndTeacher()
        {
            // Same class identity (subject, type, group: the future ClassKey from T1.4) and same slot;
            // only WeekPattern tells the two positions apart (ADR-003).
            foreach (var group in LectureGroups)
            {
                var pair = Parse().Where(e => e.SubjectShort == "SM" && e.Group == group).ToList();

                Assert.Single(pair.Select(e => (e.Subject, e.Type, e.Group)).Distinct());
                Assert.Single(pair.Select(e => (e.Day, e.Start, e.End)).Distinct());
                Assert.Equal([WeekPattern.WeekI, WeekPattern.WeekII], pair.Select(e => e.WeekPattern).Order());
            }
        }

        [Theory]
        [InlineData("OWI")]     // Ochrona własności intelektualnej, Thursday 16:00
        [InlineData("Graf.")]   // Grafika komputerowa, Thursday 17:40
        public void SingleTopLeftTriangleIsOnlyWeekI(string subjectShort)
        {
            var entries = Parse().Where(e => e.SubjectShort == subjectShort).ToList();

            Assert.Equal(LectureGroups, entries.Select(e => e.Group).Order());
            Assert.All(entries, e => Assert.Equal(WeekPattern.WeekI, e.WeekPattern));
        }

        [Fact]
        public void FlippedOptionSwapsTheWeeks()
        {
            var entries = Parse(Flipped);

            Assert.All(entries.Where(e => e.SubjectShort == "SM" && e.Teacher!.Contains("Skoczylas")),
                e => Assert.Equal(WeekPattern.WeekII, e.WeekPattern));
            Assert.All(entries.Where(e => e.SubjectShort == "SM" && e.Teacher!.Contains("Kużelewska")),
                e => Assert.Equal(WeekPattern.WeekI, e.WeekPattern));
            Assert.All(entries.Where(e => e.SubjectShort is "OWI" or "Graf."),
                e => Assert.Equal(WeekPattern.WeekII, e.WeekPattern));
        }

        [Fact]
        public void FlippedOptionKeepsWeeklyClassesEvery()
        {
            var normal = Parse().Count(e => e.WeekPattern == WeekPattern.Every);
            var flipped = Parse(Flipped).Count(e => e.WeekPattern == WeekPattern.Every);

            Assert.True(normal > 0);
            Assert.Equal(normal, flipped);
        }

        [Fact]
        public void LectureEveryOtherWeekInIsi1()
        {
            // "MS", Wednesday 12:00, for all groups: only the top-left triangle is filled
            var entry = Assert.Single(PlanParser.Parse(TestData.PathOf("isi1.pdf")).Entries,
                e => e.WeekPattern != WeekPattern.Every);

            Assert.Equal(("MS", DayOfWeek.Wednesday, "12:00"), (entry.SubjectShort, entry.Day, entry.Start));
            Assert.Equal(WeekPattern.WeekI, entry.WeekPattern);
        }

        [Theory]
        [InlineData("L 9", "L 10")]
        [InlineData("L 1", "L 2")]
        [InlineData("L 3", "L 4")]
        [InlineData("L 5", "L 6")]
        [InlineData("L 7", "L 8")]
        public void LabGroupsAlternateWeeksInIsi3(string weekIGroup, string weekIIGroup)
        {
            // "MSC" labs: two lab groups share a slot, each cell has one triangle
            // (top-left for the first group, bottom-right for the second)
            var entries = PlanParser.Parse(TestData.PathOf("isi3.pdf")).Entries
                .Where(e => e.Subject == "MSC" && e.Group is { } g && (g == weekIGroup || g == weekIIGroup))
                .ToList();

            Assert.Equal(WeekPattern.WeekI, Assert.Single(entries, e => e.Group == weekIGroup).WeekPattern);
            Assert.Equal(WeekPattern.WeekII, Assert.Single(entries, e => e.Group == weekIIGroup).WeekPattern);
            Assert.Single(entries.Select(e => (e.Day, e.Start)).Distinct());
        }

        [Fact]
        public void PdfWithoutTrianglesHasOnlyWeeklyClasses()
        {
            var entries = PlanParser.Parse(TestData.PathOf("isi7.pdf")).Entries;

            Assert.All(entries, e => Assert.Equal(WeekPattern.Every, e.WeekPattern));
        }

        [Fact]
        public void EveryIsNotAValidTriangleWeek()
        {
            var options = new ParseOptions { TopLeftTriangleWeek = WeekPattern.Every };

            Assert.Throws<ArgumentException>(() => PlanParser.Parse(TestData.PathOf(Isi5), options));
        }

        [Theory]
        [InlineData(new bool[0], "Full")]
        [InlineData(new[] { true }, "TopLeftOnly")]
        [InlineData(new[] { false }, "BottomRightOnly")]
        [InlineData(new[] { true, false }, "Split")]
        public void ShapeFollowsTheTriangles(bool[] triangleTopLeft, string expected)
        {
            // BlockShape is internal, so the expected value is passed by name
            Assert.Equal(Enum.Parse<BlockShape>(expected), PlanParser.ShapeOf(triangleTopLeft));
        }

        [Fact]
        public void WeekPatternIsSerializedByName()
        {
            var entry = new ClassEntry(DayOfWeek.Tuesday, "14:00", "15:30", "Subject", null, "Wykład",
                null, null, null, WeekPattern.WeekII);

            var json = JsonSerializer.Serialize(entry);
            Assert.Contains("\"WeekPattern\":\"WeekII\"", json);
            Assert.Equal(WeekPattern.WeekII, JsonSerializer.Deserialize<ClassEntry>(json)!.WeekPattern);
        }

        [Fact]
        public void MissingWeekPatternReadsAsEvery()
        {
            const string json = """{"Day":"Monday","Start":"08:30","End":"10:00","Subject":"S","Type":"Wykład"}""";

            Assert.Equal(WeekPattern.Every, JsonSerializer.Deserialize<ClassEntry>(json)!.WeekPattern);
        }
    }
}
