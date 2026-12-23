---
name: ef-migration
description: Add an EF Core migration to degra-parser-api - schema changes and data migrations of the jsonb schedule data - with the integration test that proves it works on an empty database and on one with data.
argument-hint: "<MigrationName in PascalCase>"
---

Add migration **$ARGUMENTS**.

1. **Tool.** From the repo root: `dotnet tool restore` (dotnet-ef is pinned in `dotnet-tools.json`).
2. **Generate** (from `degra-parser-api/degra-parser-api`): `dotnet ef migrations add $ARGUMENTS`.
   No DB connection is needed for this step.
3. **Review the generated `<timestamp>_$ARGUMENTS.cs`** (skip the `.Designer.cs`): `Up` does what was intended, `Down`
   reverses it, nothing unrelated was picked up from model drift. Names in the DB are English.
4. **Data in `schedules."Data"` (jsonb).** If the parser's public records changed shape, stored rows must be rewritten in
   the same migration with `migrationBuilder.Sql(...)`. Follow `20261222111356_DayOfWeekAsEnglishName.cs`:
   - a summary comment explaining why and what;
   - SQL that is idempotent (running it twice is harmless) and a `Down` that converts back;
   - `UPDATE schedules SET "ContentHash" = '';` when rows must be re-parsed by the next sync.
   A data-only migration still has an empty-looking model diff; that is expected.
5. **Test** in `degra-parser-api/api.IntegrationTests`:
   - empty DB: covered by `PostgresFixture` running `MigrateAsync` for every test class;
   - DB with data: for data migrations, write a test class like `DayOfWeekMigrationTests` with its own
     `IClassFixture<PostgresFixture>`: migrate to the previous migration, insert old-format rows with raw SQL, migrate
     forward, read through EF the way the API does; also test `Down` when it carries data.
   Run `dotnet test degra-parser-api/api.IntegrationTests --nologo -v q` (Docker must be running).
6. **Remind the user** the API does not migrate on startup: they apply it locally with `dotnet ef database update`
   (connection string from user-secrets). Add a CHANGELOG entry if the change is visible to users.
