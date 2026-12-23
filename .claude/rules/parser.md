---
paths:
  - "parser/**"
---

# Parser rules

- `PlanParser` is a `static partial class` split across `PlanParser.cs` and `PlanParserMethods.cs`. Geometry and
  intermediate types (`Box`, `TextRun`, `Block`, …) are `internal` in `Models.cs`; only `Schedule`, `TimePeriod`,
  `TimeRange`, `GroupNode` and `ClassEntry` are public, and they are the stored JSON format (see CLAUDE.md).
- Problems found while parsing go into `Schedule.Warnings`, not exceptions; the parser should still return what it
  could read.
- `ClassEntry.Day` is `System.DayOfWeek`, serialized by English name (`"Monday"`). No Polish strings in data.
- Every parser bug gets a regression test with a real PDF (or fragment) in `testData/` (NFR-MAINT-03). New PDFs are
  picked up automatically by `TestData.AllPdfs` (invariant and golden file tests); add its `.expected.json`.
- Golden files (`testData/*.expected.json`) are regenerated, never edited by hand: use the `update-golden` skill.
  To see what changed, read `git diff`, not the whole JSON files.
- Don't open the PDFs in `testData/` (they are binary and cost many tokens); work from the parse result instead.
- The parser library must not write to the console (debt item for T0.4).
