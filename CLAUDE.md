# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

A web app that downloads class-schedule PDFs from the university's "degra" site, parses them, stores them in
PostgreSQL and shows a clean per-group view. One .NET solution (`degra-parser.slnx`) plus an Angular app:

- `parser/degra.parser/` — PDF parsing library (PdfPig), a CLI, parser tests with real PDFs in `testData/`.
- `degra-parser-api/` — ASP.NET Core 10 API, EF Core + Npgsql, `api.UnitTests` (no Docker),
  `api.IntegrationTests` (Testcontainers PostgreSQL), `docker-compose.yml` (Postgres 17 + API).
- `degra-parser-web/` — Angular 22 (standalone, signals, `httpResource`), Vitest, ESLint.

Area-specific guidance is in `.claude/rules/` and loads only when you work on files in that area.

## Docs and planning

`docs/` is **in Polish**: requirements `02`/`03` (IDs like `FR-SYN-04`, `NFR-MAINT-03`), target architecture and data
model `04`, ADRs `05`, test strategy and process `06`, task plan `07` (tasks `T1.4`, milestones M0–M9, each milestone
= minor release). The docs are long: to look something up, use the `docs-reader` subagent instead of reading whole
files into the main context. Each plan task is a GitHub issue titled `T<n>.<k> <name>`.

## Commands

```bash
dotnet build degra-parser.slnx
dotnet test parser/degra.parser/degra.parser.test             # parser tests
dotnet test degra-parser-api/api.UnitTests                    # fast, no Docker
dotnet test degra-parser-api/api.IntegrationTests             # needs Docker running (Testcontainers)
dotnet test <project> --filter "FullyQualifiedName~GoldenFileTest"   # one class or method
```

Run only the test projects for the area you changed, and keep output short:
`dotnet test <project> --nologo -v q` (failures are still printed in full).

Frontend, from `degra-parser-web/`: `npm test -- --no-watch`, `npm run lint`, `npm run build`, `npm start`
(`ng serve` on :4200, `/api` proxied via `proxy.config.json`).

Local stack: `cd degra-parser-api && docker compose up -d db` (needs `.env` from `env.example`); API via `dotnet run`
on :5212 or `docker compose up -d --build` on :8080. The API does not apply migrations on startup.

CI (`.github/workflows/`) runs the same commands; each workflow triggers only on changes under its own paths.

## Architecture: the big picture

`ScheduleSyncService` (a `BackgroundService`) downloads the PDF of every active source in `schedules` (rows added by
`SourceDiscoveryService`), hashes it, and only when the hash changed calls `PlanParser.Parse(path)` and updates that row.
`SchedulesController` serves `GET /api/schedules` (list without the parsed data) and `/{id}`.

**The parser's output is stored as-is in a `jsonb` column** (ADR-012): `Schedule.Data` is the `degra.parser.Schedule`
record, serialized by a value converter in `AppDbContext` (camelCase). There is no classes table. So the parser's
public records (`parser/degra.parser/degra.parser/Models.cs`) are, at the same time, the DB format, the API contract and
the frontend model (`degra-parser-web/src/app/models.ts`, kept in sync by hand). Changing them needs:
golden files updated, a data migration for stored rows, and `models.ts` updated. Use the `ef-migration` and
`update-golden` skills.

Target layering of the API (`Domain/` pure logic, `Services/`, `Auth/`, `Calendar/`, …) and the full data model:
`docs/04-architektura.md` §4.2–4.3. Its "technical debt" table lists known issues and the task that fixes each:
don't fix those in passing, they belong to their task.

## Conventions

- **Language (ADR-016):** code, comments, logs, DB names, README, commits and PRs in English; `docs/` in Polish;
  UI text in Polish.
- **Branches:** `develop` is the default branch. Task branches `feature/T1.4-class-key` (or `fix/…`, `docs/…`) come
  off `develop`; one plan task per PR; PR title `T1.4: Add ClassKey`, body from `.github/pull_request_template.md`
  with `Closes #N` and requirement IDs. `main` gets only milestone releases and hotfixes.
- Time is always injected (`TimeProvider`); no `DateTime.Now` in logic.
- Update `CHANGELOG.md` (`Unreleased`, Keep a Changelog) for user-visible changes, and `docs/`/README when scope, data
  model, API or decisions change.
- Workflow skills: `/start-task T1.4` and `/finish-task`; `frontend-ui`, `update-golden` and `ef-migration` load on their own when the work needs them.
