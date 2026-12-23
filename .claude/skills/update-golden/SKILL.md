---
name: update-golden
description: Regenerate the parser's golden files (testData/*.expected.json) after an intended change in parser output, and review the diff. Use when GoldenFileTest fails because of a deliberate parser or model change, or after adding a new PDF to testData.
---

1. Run the parser tests once normally to see which golden files differ:
   `dotnet test parser/degra.parser/degra.parser.test --nologo -v q`
   If other tests (invariants, DayOfWeek) fail too, fix those first: the golden files must not absorb a bug.
2. Regenerate with `UPDATE_GOLDEN=1`:
   - bash: `UPDATE_GOLDEN=1 dotnet test parser/degra.parser/degra.parser.test --nologo -v q`
   - PowerShell: `$env:UPDATE_GOLDEN = "1"; dotnet test parser/degra.parser/degra.parser.test --nologo -v q; Remove-Item Env:UPDATE_GOLDEN`
3. Run the tests again without the variable; all must pass.
4. Review: `git diff --stat -- parser/degra.parser/testData/`, then `git diff -U1 -- parser/degra.parser/testData/`
   (read the diff, not the whole JSON files). Tell the user, per file: how many entries/warnings changed and what kind
   of change it is. Point out anything that does not follow from the intended change (lost entries, new warnings,
   changed teachers or rooms).
5. If the shape of the JSON changed (field added, renamed, type changed), remind the user it also needs a data
   migration for stored schedules (`ef-migration` skill), an update to `degra-parser-web/src/app/models.ts`, and a
   CHANGELOG entry.
