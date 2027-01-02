# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).
Each milestone from `docs/07-plan-prac.md` is released as a minor version (M2 = 0.2.0, …, M9 = 1.0.0).

## [Unreleased]

### Added

- Pull request template and this changelog.
- `GET /health/sync`: time of the last successful sync, number of active sources and of those with an error, and
  warnings. Returns 503 (`Unhealthy`) when the last success is more than 2 h old, 200 otherwise (`Healthy`, or
  `Degraded` when a source fails or the calendar of the next semester is missing 7 days before the current one ends).
- Validation of synced schedules: a new version is rejected, and the last good one stays, when the parser fails, finds
  no classes, or more than 30% of the classes disappeared. The reason is logged as a warning and stored in
  `LastError`; the next round tries again. The 30% rule does not apply to the first change after a new semester
  starts (by the academic calendar) or when `ContentHash` was cleared.
- Automatic discovery of schedules: every 6 h the API reads the degra list of full-time schedules and keeps one
  source per PDF for the programs in `ScheduleSync:Programs` (default `INF1`, `INF2`), with study mode, program and
  semester. A schedule that is no longer listed is marked inactive and is not downloaded; a new `?id=` in a PDF's URL
  (degra changes it even for the same file) keeps its row. The first sync after startup waits for the first
  discovery, so new schedules are downloaded right away. A list page that cannot be read leaves the sources as they
  were. Requests to degra send the `ScheduleSync:UserAgent` header. Requires the new EF Core migration
  `AddScheduleSourceMetadata`.
- Academic calendar: semesters with every day marked as a class day of week I, II or both (I/II), or as a free day,
  written by hand from the university's calendar image to `Calendar/<semester>.json` (winter 2026/27 included).
  The file is validated and loaded into the new `semesters` and `academic_days` tables on every start;
  `GET /api/semesters/current` returns the current semester (by the date in Warsaw) with its days, or 404 between
  semesters. Requires the new EF Core migration `AddAcademicCalendar`.
- Week pattern of a class: every entry has `weekPattern` (`"Every"`, `"WeekI"` or `"WeekII"`) in parser output and in
  the API (`entries[].weekPattern`), replacing `part`. The week of the top-left triangle is configurable globally
  (`ScheduleSync:TopLeftTriangleWeek`) and per schedule (`ScheduleSync:TriangleWeekOverrides`).
- Golden file tests for the parser: the full parse result of every PDF in `testData/` is compared with an approved
  `*.expected.json` snapshot; `UPDATE_GOLDEN=1` regenerates the snapshots for an intended change.

### Changed

- Schedules are synced from the discovered sources instead of `ScheduleSync:Urls`, which is removed. PDFs are checked
  every 15 min by default (`ScheduleSync:IntervalMinutes`, was 1 min in `appsettings.json`).
- `GET /api/schedules` returns the list of schedules without the parsed data and replaces `GET /api/schedules/lite`,
  which is removed. Each item also has `studyMode`, `program`, `semesterNumber`, `isActive` and `checkedAt`; active
  schedules come first, then the most recently changed.
- `updatedAt` of a schedule is now `syncedAt` (when its content last changed), next to the new `checkedAt` (when it was
  last confirmed current). The reason of a failed sync is stored in the database (`LastError`).
  `GET /api/schedules/{id}` no longer returns `contentHash`. Requires the new EF Core migration
  `SplitScheduleTimestamps`, which keeps the existing times.
- `GET /api/schedules` and `/{id}` leave out sources whose PDF has not been downloaded yet.
- Day of week is an English enum name (`"Monday"`) instead of a Polish string (`"Poniedziałek"`) in parser output
  and in the API (`entries[].day`). The frontend translates it to Polish for display. A data migration rewrites
  schedules already stored in the database and forces them to be re-parsed on the next sync.
- `entries[].part` is removed from the API. A data migration converts stored schedules and forces them to be re-parsed
  on the next sync; a changed triangle week setting also re-parses unchanged PDFs.
- The parser reports a block in a day column past Sunday as a warning and skips it, instead of storing `"Nieznany"`.

### Fixed

- A cell with only one filled triangle (a class in one week type only) was read as a weekly class; it is now
  `WeekI` or `WeekII`. Found in `isi1`, `isi3` and `isi5`.

## [0.1.0] - 2026-12-16

Initial prototype.

### Added

- PDF schedule parser with a CLI.
- API with background synchronization of schedules from degra and endpoints to read them.
- PostgreSQL storage with EF Core, Docker Compose setup.
- Angular frontend with a basic schedule view.
- CI for backend and frontend.
- Project documentation in `docs/` (Polish).

[Unreleased]: https://github.com/Miczejko/Degra-Parser-Pb/compare/v0.1.0...HEAD
[0.1.0]: https://github.com/Miczejko/Degra-Parser-Pb/releases/tag/v0.1.0
