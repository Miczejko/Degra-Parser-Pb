---
name: finish-task
description: Finish the current task branch - run the checks for the areas that changed, walk the Definition of Done, update CHANGELOG/docs, then commit and open a PR to develop following the repo's PR template.
disable-model-invocation: true
---

Finish the task on the current branch.

1. **What changed.** `git fetch origin` and `git diff --stat origin/develop...HEAD` plus uncommitted changes
   (`git status`). Get the task ID from the branch name (`feature/T1.4-...`).
2. **Checks, only for the areas that changed** (keep output short with `--nologo -v q`):
   - `parser/**`: `dotnet test parser/degra.parser/degra.parser.test`
   - `degra-parser-api/**`: `dotnet test degra-parser-api/api.UnitTests`, then
     `dotnet test degra-parser-api/api.IntegrationTests` (needs Docker; if it is not running, say so, don't skip silently)
   - `degra-parser-web/**`: from `degra-parser-web/`: `npm run lint`, `npm test -- --no-watch`, `npm run build`
   Fix failures before going on. Report what ran and what passed.
3. **Definition of Done** (`docs/06-testy-i-jakosc.md` §6.2 and `.github/pull_request_template.md`). Check and report:
   - tests on the right level exist for the new behaviour (a regression test for a bug fix);
   - schema/stored-data changes are a migration with an integration test;
   - new config has defaults, validation and an `env.example` / README entry;
   - no secrets or personal data in code or logs;
   - English in code/comments/logs, Polish in UI text.
4. **Docs.** User-visible change → add it under `## [Unreleased]` in `CHANGELOG.md`. Change to scope, data model, API
   or decisions → update the matching `docs/` file (in Polish) or README. In `docs/04-architektura.md`, strike through
   a technical-debt row this task fixes, as done for T1.2.
5. **Commit.** Show the user the summary and the proposed commit message (English, imperative). Commit only after
   they agree.
6. **PR.** Draft a PR to `develop`: title `T1.4: <English description>`, body filled from
   `.github/pull_request_template.md` (Summary, `Closes #N`, requirement IDs, how it was tested with the boxes that
   apply ticked, Screenshots section only for UI changes). Push and run `gh pr create --base develop` only after the
   user confirms.
