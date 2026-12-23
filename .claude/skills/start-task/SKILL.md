---
name: start-task
description: Start a task from the project plan (docs/07-plan-prac.md), e.g. "/start-task T1.4". Gathers the task's scope, requirements and tests, creates the task branch from develop and proposes a plan before any code is written.
argument-hint: "<task id, e.g. T1.4>"
disable-model-invocation: true
---

Start plan task **$ARGUMENTS**.

1. **Scope.** Ask the `docs-reader` subagent for task $ARGUMENTS: its full entry in `docs/07-plan-prac.md`, the text of
   every requirement (FR/NFR) and ADR it references, and related rows of the technical-debt table in
   `docs/04-architektura.md`. Don't read the docs yourself.
2. **Issue.** Find the GitHub issue titled `$ARGUMENTS ...` with `gh issue list --search "$ARGUMENTS in:title"` and note
   its number for `Closes #N`. If `gh` is unavailable, ask the user for the number.
3. **Dependencies.** If a task listed under "Zależy" is not merged into `develop` yet, stop and tell the user.
4. **Branch.** Check `git status` is clean, then
   `git fetch origin && git switch --no-track -c feature/$ARGUMENTS-<short-english-slug> origin/develop`
   (`fix/` or `docs/` prefix if the task is a fix or docs only).
   `--no-track` matters: without it the branch tracks `origin/develop` and a plain `git push` is refused (or, with
   `HEAD:develop`, would push straight to `develop`). The first push is `git push -u origin HEAD`.
5. **Plan.** Present, briefly:
   - what changes, by area (parser / API / web / docs), and the files you expect to touch;
   - tests to add, at the levels from `docs/06-testy-i-jakosc.md` and the task's "Testy" line, including the edge cases
     it lists;
   - whether the change touches the stored JSON / API contract (then it needs golden files, a data migration and
     `models.ts`);
   - open questions.
   Wait for the user's go-ahead before writing code.
