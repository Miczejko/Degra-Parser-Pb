# Degra-Parser-Pb
Web app that automatically parses pdf from degra and shows it cleanly and individually for your group

## Repository structure

| Folder | Contents |
|---|---|
| `parser/` | PDF schedule parsing library (`degra.parser`) and a CLI |
| `degra-parser-api/` | API (ASP.NET Core, EF Core, PostgreSQL) and `docker-compose.yml` |
| `degra-parser-web/` | Frontend (Angular) |

## Running in development

### Requirements

- .NET SDK 10
- Docker (PostgreSQL database and, optionally, the API)
- Node.js + npm and the Angular CLI: `npm install -g @angular/cli`
- EF Core tool: `dotnet tool install --global dotnet-ef`

### 1. Database configuration (once)

In `degra-parser-api/`, copy `env.example` to `.env` and set your own values
(`.env` is in `.gitignore`):

```
DB_USER=planpb
DB_PASSWORD=<your-password>
DB_NAME=planpb
```

`docker-compose.yml` reads these values from `.env`.

### 2. Database

```bash
cd degra-parser-api
docker compose up -d db
```

The database is available on `localhost:5432` (for DBeaver and for an API run locally).

### 3. Migrations (once, and after every new migration)

The API does **not** apply migrations on startup. Apply them manually:

```bash
cd degra-parser-api/degra-parser-api
dotnet ef database update
```

`dotnet ef` takes the connection string from user-secrets (see below).

### 4. API

There are two options.

**a) In Docker** (API on `http://localhost:8080`):

```bash
cd degra-parser-api
docker compose up -d --build
```

The connection string is defined in `docker-compose.yml` and built from the values in `.env`.

**b) Locally** (Visual Studio or `dotnet run`, API on `http://localhost:5212`):

The connection string is kept in user-secrets, not in the repository:

```bash
cd degra-parser-api/degra-parser-api
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=<DB_NAME>;Username=<DB_USER>;Password=<DB_PASSWORD>"
dotnet run
```

The values must match the `.env` file from step 1.

Check: `http://localhost:8080/health/db` (Docker) or `http://localhost:5212/health/db` (local)
returns `Connection Healthy`. `/health/sync` shows the state of the schedule sync: 503 when no schedule was checked
successfully in the last 2 h, `Degraded` with 200 when single schedules fail or the next academic calendar is missing.

After startup, `SourceDiscoveryService` reads the degra list page (`ScheduleSync:ListPageUrl`) every
`ScheduleSync:DiscoveryIntervalMinutes` minutes (default 6 h) and stores the schedules of the programs in
`ScheduleSync:Programs` (default `INF1`, `INF2`; codes are the program prefix + degree, e.g. `MS2`) as sources.
A schedule that is no longer listed is marked inactive. `ScheduleSyncService` downloads the PDF of every active
source every `ScheduleSync:IntervalMinutes` minutes (default 15) and stores the parsed schedule.

Classes held only in week I or week II are drawn in the PDF as triangles in a cell. By default the top-left triangle
is week I. `ScheduleSync:TopLeftTriangleWeek` (`WeekI` or `WeekII`) changes this for all schedules, and
`ScheduleSync:TriangleWeekOverrides` changes it for single schedules, keyed by the start of the PDF file name
(`"isi"` = all `isi*.pdf`, `"isi5"` = only `isi5.pdf`; the longest matching key wins). Invalid values stop the API at
startup. A changed setting re-parses the affected schedules on the next sync.

### 5. Frontend

```bash
cd degra-parser-web
npm install
ng serve
```

The app runs on `http://localhost:4200`. Requests to `/api/...` are forwarded to the API
by the proxy defined in `degra-parser-web/proxy.config.json`. Set its `target` to the API address:
`http://localhost:8080` (API in Docker) or `http://localhost:5212` (API run locally).
Restart `ng serve` after changing the file.

## Tests and linting

Backend:

```bash
dotnet test
```

The API tests start their own PostgreSQL container (Testcontainers), so Docker must be running.

Frontend (from `degra-parser-web/`):

```bash
npm test -- --no-watch   # unit tests (Vitest)
npm run lint             # ESLint (angular-eslint)
```

## CI/CD

- **CI (backend):** the `CI Backend` GitHub Actions workflow (`.github/workflows/ci-backend.yml`)
  restores, builds and tests the whole `degra-parser.slnx` solution on pushes and pull requests
  to `main` and `develop`. It runs only when backend files change.
- **CI (frontend):** the `CI Frontend` workflow (`.github/workflows/ci-frontend.yml`) runs
  `npm run lint`, the unit tests and a production build of `degra-parser-web` on pushes and pull
  requests to `main` and `develop`. It runs only when frontend files change.
- **CD:** not set up yet. There is no automated deployment.
