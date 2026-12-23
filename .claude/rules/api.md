---
paths:
  - "degra-parser-api/**"
---

# API rules

- Schema and stored-data changes only through EF Core migrations (`ef-migration` skill). The generated
  `*.Designer.cs` files are not worth reading; `AppDbContextModelSnapshot.cs` shows the current model.
- A change to the parser's public records changes JSON already stored in `schedules."Data"`: write a data migration
  with `migrationBuilder.Sql(...)` (pattern: `20261222111356_DayOfWeekAsEnglishName`, idempotent, with `Down`) and
  clear `ContentHash` when stored rows must be re-parsed on the next sync.
- New configuration: a typed options class with defaults (like `ScheduleSyncOptions`), validated at startup
  (`ValidateOnStart`, NFR-MAINT-05), plus an entry in `env.example` / README when it comes from the environment.
- Pure domain logic (planned `Domain/`) has no EF or HTTP dependencies and is tested in `api.UnitTests`, which must
  stay fast and Docker-free. Anything touching the DB, HTTP pipeline or migrations goes to `api.IntegrationTests`.
- Integration tests use `PostgresFixture` (container started once, `MigrateAsync`). A test class that moves the
  schema back and forth gets its own `IClassFixture<PostgresFixture>` (see `DayOfWeekMigrationTests`).
- Background services take `TimeProvider`, `IHttpClientFactory` and `IServiceScopeFactory` (DbContext is scoped);
  expose a method that runs one round so tests don't wait on timers (`ScheduleSyncService.SyncAllAsync`).
- Security tests (docs/06 §6.1): someone else's resource returns 404, not 403.
- Times: `timestamptz` (UTC) for technical timestamps, local `date`/`time` in Europe/Warsaw for classes (ADR-013).
