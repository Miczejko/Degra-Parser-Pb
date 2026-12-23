---
name: finish-task
description: Finish the current task branch - run every check (all backend and frontend tests), walk the Definition of Done, then propose commits, the PR title and the PR description, and ask whether Claude should carry them out or the user will.
disable-model-invocation: true
---

Finish the task on the current branch. This skill **checks and proposes**; it does not commit, push or open a PR
until the user says so at the end.

## 1. What changed

- `git fetch origin`, then `git status`, `git log --oneline origin/develop..HEAD` and
  `git diff --stat origin/develop...HEAD` plus uncommitted changes.
- Task ID from the branch name (`feature/T1.4-...`); issue number with
  `gh issue list --state all --search "<task id> in:title"` (for `Closes #N`).
- Check `git rev-parse --abbrev-ref @{u}`: if the branch tracks `origin/develop` (or another branch than its own
  name), note it for step 5 — the push must be `git push -u origin HEAD`, never `HEAD:develop`.

## 2. Run every check

Run all of them, whatever area changed, from the repo root (keep output short with `--nologo -v q`):

1. `dotnet build degra-parser.slnx`
2. `dotnet test parser/degra.parser/degra.parser.test`
3. `dotnet test degra-parser-api/api.UnitTests`
4. `dotnet test degra-parser-api/api.IntegrationTests` — needs Docker. If Docker is not running, say so and ask the
   user to start it; don't skip it silently.
5. From `degra-parser-web/`: `npm run lint`, `npm test -- --no-watch`, `npm run build` (note the bundle size).

Report a short table: check, result, test counts. If something fails, show the failing test and its message, give
the likely cause and a proposed fix, and stop to ask before changing code.

## 3. Definition of Done

Go through `docs/06-testy-i-jakosc.md` §6.2 and `.github/pull_request_template.md` and report each point as
done / missing / not applicable:

- tests on the right level for the new behaviour (a regression test for a bug fix);
- schema or stored-data changes are a migration with an integration test (empty DB and DB with data);
- new config has defaults, validation and a README / `env.example` entry;
- no secrets or personal data in code or logs;
- English in code, comments and logs; Polish in UI text;
- user-visible change → entry under `## [Unreleased]` in `CHANGELOG.md`;
- change to scope, data model, API or decisions → matching `docs/` file (Polish) or README; a technical-debt row in
  `docs/04-architektura.md` that this task fixes is struck through.

For anything missing, propose the exact change (file and text). Don't edit yet.

## 4. Proposal

Present, ready to copy:

**Commits.** If there are uncommitted changes, group them into logical commits (e.g. parser, API, web, docs; a
commit should build and pass tests on its own where possible). For each: the files, and a message in English,
imperative mood, subject ≤ 72 characters, optional body explaining why. If the work is already committed, list the
existing commits and suggest a better message only where one is unclear.

**PR title.** `T1.4: <English description>` (task ID + short description).

**PR description.** The full body following `.github/pull_request_template.md`, in a fenced `markdown` block:
Summary (what and why, by area, with any API contract change called out), `Closes #N`, requirement IDs, how it was
tested (tick the boxes that apply, with the test counts from step 2), checklist, Screenshots section only for UI
changes (360 px and desktop), and the attribution line at the end.

**Commands.** The exact commands that would carry it out, so the user can run them:
```
git add <files> && git commit -m "<message>"      # one line per proposed commit
git push -u origin HEAD
gh pr create --base develop --title "<title>" --body-file <file>
```

## 5. Ask

End with one question, in the user's language: should Claude carry out the commits, push and PR as proposed, or
will the user do it? Wait for the answer. If Claude does it, follow the proposal exactly (with any changes the user
asked for) and give the PR link. Never push to `develop` or `main` directly, and never merge.
