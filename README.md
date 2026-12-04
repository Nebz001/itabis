# ITABIS

IT asset borrowing and inventory system (OJT project GT-OJT-01). Training project: use synthetic data only.

Status: runnable skeleton (task A03). There is no login and there are no features yet. The home page calls `GET /api/health` and shows whether the API and its database are reachable.

## Folders

| Folder | What it holds |
|---|---|
| `api/` | ASP.NET Core Web API (.NET 10), EF Core with Npgsql |
| `api.Tests/` | xUnit tests using WebApplicationFactory |
| `client/` | Angular 22 app (strict mode) with Tailwind CSS 4 |
| `docs/` | Design docs, `db-setup.sql` (optional limited database user), AI use log |
| `Itabis.slnx` | Solution file for `api/` and `api.Tests/` |

Rules for AI coding agents are in `AGENTS.md` and `CLAUDE.md`.

## Prerequisites

- [.NET SDK 10](https://dotnet.microsoft.com/download) (`dotnet --version` should start with `10.`)
- Node.js `^22.22.3`, `^24.15.0` or `>=26` with npm 8 or newer (Angular 22 requirement)
- PostgreSQL 15 or newer, and pgAdmin (the setup was tested on PostgreSQL 18)
- The HTTPS dev certificate trusted on your machine: run `dotnet dev-certs https --trust` once

## Setup from a fresh clone

### 1. Create the database

In pgAdmin, connected as a superuser (`postgres`), run `docs/db-setup.sql` once. It creates the `itabis_app` login (no superuser, no create-database, no create-role) and two empty databases owned by it: `itabis` (the app) and `itabis_test` (the tests). Replace the password placeholder first and run the two `CREATE DATABASE` statements one at a time. The app and the tests connect as `itabis_app` only, never as `postgres`.

### 2. Give the API its connection string (user-secrets)

The connection string is never stored in a committed file. Store it in .NET user-secrets, which keeps it in your user profile outside the repository:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=itabis;Username=itabis_app;Password=YOUR_PASSWORD" --project api
dotnet user-secrets set "ConnectionStrings:TestConnection" "Host=localhost;Port=5432;Database=itabis_test;Username=itabis_app;Password=YOUR_PASSWORD" --project api
```

Replace `YOUR_PASSWORD` with the password you chose in `docs/db-setup.sql`. Never put the real password in a committed file. The second secret is used only by `dotnet test` (see Test, lint and format).

`api/appsettings.Example.json` shows the shape of the setting with placeholder values. It is documentation only and is never loaded.

### 3. Create the tables

Schema changes happen only through EF Core migrations. This creates the asset tables in the `itabis` database:

```bash
dotnet ef database update --project api
```

The first run on an empty database logs a failed `SELECT` on `__EFMigrationsHistory` (the table does not exist yet). This is expected: EF Core then creates the table and applies the migration.

When the API starts in Development and both tables are empty, it adds synthetic sample data (4 categories, 12 asset units). It never seeds outside Development, and never when the tables already have rows. If the database is down or not migrated, the API still starts and logs a warning.

### 4. Install client packages

```bash
cd client
npm ci
```

## Run

Use two terminals.

```bash
# Terminal 1: the API (https://localhost:7029)
dotnet run --project api --launch-profile https
```

```bash
# Terminal 2: the client (http://localhost:4200)
cd client
npm start
```

Open <http://localhost:4200>. The Angular dev server forwards every `/api` request to the API (`client/proxy.conf.json`), so the browser only talks to one origin. This is what lets us use cookie login later without CORS.

What you should see on the home page:

| Result | Meaning |
|---|---|
| API Running, Database Connected | Everything works. |
| API Running, Database Not connected | The API is up but cannot reach PostgreSQL. Check that PostgreSQL is running and the user-secret is set (step 2). |
| "Can't reach the API" | The API is not running. Start terminal 1. |

You can also check the API directly: `https://localhost:7029/api/health` returns `{"status":"ok","database":"up"}`.

The asset list is at <http://localhost:4200/assets> (also linked in the page header). It is read only. Its data comes from `GET /api/assets?page=1&pageSize=20` (page size 1 to 100). This endpoint is anonymous for now and gets a login requirement in task A11.

## Test, lint and format

| Purpose | Command (run from the repository root unless noted) |
|---|---|
| Build the API | `dotnet build` |
| Test the API | `dotnet test` |
| Check API formatting | `dotnet format --verify-no-changes` |
| Fix API formatting | `dotnet format` |
| Build the client | `cd client && npm run build` |
| Test the client | `cd client && npm test` |
| Lint the client | `cd client && npm run lint` |

`dotnet test` needs PostgreSQL running and touches only `itabis_test`, never your dev database `itabis`. Every API test, including the health tests, runs with the environment set to `Testing` (no user-secrets for the app, no sample-data seeder) and uses the `TestConnection` user-secret from step 2. The test database must already exist (created by `docs/db-setup.sql`, because `itabis_app` cannot create databases). The tests apply the migrations to it themselves and empty its tables, so they refuse to run against any database that is not named exactly `itabis_test`, and a test fails if the test host uses another one.

Instead of the user-secret you can set the environment variable `ITABIS_TEST_CONNECTION` to the same value. Client tests need no database.

## Troubleshooting

- **Home page says "Can't reach the API", but the API is running.** Run the API with `--launch-profile https`. The dev proxy targets `https://localhost:7029`.
- **Browser warns about the certificate.** Run `dotnet dev-certs https --trust` and restart the browser.
- **`database: "down"` although PostgreSQL is running.** Check that the user-secret exists and matches the user (`itabis_app`) and password you set in `docs/db-setup.sql`: `dotnet user-secrets list --project api` (this prints the value, so don't share your screen).
- **`role "…" does not exist`.** The `Username` in the user-secret is misspelled or not a real role. It should be `itabis_app`. Set the secret again (step 2).
- **"password authentication failed".** The password in the user-secret differs from the one you set for `itabis_app` in `docs/db-setup.sql`, or the secret has none. Set the secret again (step 2).
- **`database "itabis" does not exist`.** Run `docs/db-setup.sql` (step 1).
- **Assets page is empty, or the API log says `Development seeding skipped`.** The tables are missing. Run `dotnet ef database update --project api` (step 3), then restart the API.
- **`No test database configured`.** Set the `TestConnection` user-secret or `ITABIS_TEST_CONNECTION` (see Test, lint and format).
- **To see the exact reason a connection failed,** run `dotnet test --filter "FullyQualifiedName~database_up" --logger "console;verbosity=detailed"` and look for the `Npgsql.PostgresException` line. It never contains a password.

## Rules for contributors

- Never commit secrets, connection strings or real personal data.
- Schema changes happen only through EF Core migrations.
- Commits and pushes are done by a human after reviewing the diff.
