namespace degra.parser.test
{
    /// <summary>Locates the source testData/ folder and lists the PDFs in it.</summary>
    public static class TestData
    {
        /// <summary>
        /// Absolute path of parser/degra.parser/testData in the source tree (not a copy in bin/),
        /// so golden files written in update mode land where git sees them.
        /// </summary>
        public static string Dir { get; } = FindDir();

        public static string PathOf(string fileName) => Path.Combine(Dir, fileName);

        public static TheoryData<string> AllPdfs()
        {
            var data = new TheoryData<string>();
            foreach (var f in Directory.GetFiles(Dir, "*.pdf").Order(StringComparer.Ordinal))
                data.Add(Path.GetFileName(f));
            return data;
        }

        private static string FindDir()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                var candidate = Path.Combine(dir.FullName, "testData");
                if (Directory.Exists(candidate))
                    return candidate;
            }
            throw new DirectoryNotFoundException(
                $"testData/ not found in any parent of {AppContext.BaseDirectory}");
        }
    }
}
