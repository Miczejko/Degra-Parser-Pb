namespace degra.parser.test
{
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using degra.parser;

    /// <summary>
    /// Compares the full parse result of every PDF in testData/ with an approved snapshot
    /// (testData/&lt;name&gt;.expected.json). Any change in parser output shows up as a diff of that file.
    ///
    /// To accept an intended change, regenerate the files and review the diff:
    ///   PowerShell: $env:UPDATE_GOLDEN = "1"; dotnet test; Remove-Item Env:UPDATE_GOLDEN
    ///   bash:       UPDATE_GOLDEN=1 dotnet test
    ///   then:       git diff -- testData/
    /// </summary>
    public class GoldenFileTest
    {
        private const string UpdateVariable = "UPDATE_GOLDEN";

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            // Keep Polish letters readable in diffs ("ł", not "\u0142").
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        private static bool UpdateMode =>
            Environment.GetEnvironmentVariable(UpdateVariable) is "1" or "true";

        [Theory, MemberData(nameof(TestData.AllPdfs), MemberType = typeof(TestData))]
        public void MatchesGoldenFile(string pdf)
        {
            var schedule = PlanParser.Parse(TestData.PathOf(pdf));
            var actual = Serialize(schedule);
            var goldenPath = TestData.PathOf(Path.ChangeExtension(pdf, ".expected.json"));

            if (UpdateMode)
            {
                File.WriteAllText(goldenPath, actual);
                return;
            }

            Assert.True(File.Exists(goldenPath),
                $"Missing golden file {Path.GetFileName(goldenPath)}. " +
                $"Run the tests with {UpdateVariable}=1, review the generated file and commit it.");

            var expected = Normalize(File.ReadAllText(goldenPath));
            Assert.Equal(expected, actual);
        }

        [Theory, MemberData(nameof(TestData.AllPdfs), MemberType = typeof(TestData))]
        public void ParsingIsDeterministic(string pdf)
        {
            var first = Serialize(PlanParser.Parse(TestData.PathOf(pdf)));
            var second = Serialize(PlanParser.Parse(TestData.PathOf(pdf)));

            Assert.Equal(first, second);
        }

        private static string Serialize(Schedule schedule) =>
            Normalize(JsonSerializer.Serialize(schedule, JsonOptions)) + "\n";

        // Golden files are stored with LF; git may check them out with CRLF on Windows.
        private static string Normalize(string text) => text.Replace("\r\n", "\n");
    }
}
