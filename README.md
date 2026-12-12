# ProtectYou Claims Workbench

A workbench for claims adjusters: triage the caseload, review a claim, change its status, add notes and documents, message repairers and see outstanding exposure.

## Run locally

Prerequisites: .NET SDK 10, Node.js 22.12 or later, and SQL Server (Developer or Express).

**1. Database**

- Local SQL Server: the default connection string in `backend/Claims.Api/appsettings.json` uses `localhost` with Windows Authentication. For Express, change the server to `localhost\SQLEXPRESS`.
**2. API** (http://localhost:5030). The database is created, migrated and seeded on startup.

```
cd backend/Claims.Api
dotnet run
```

API docs: http://localhost:5030/scalar/v1 (Development only). Health: `/health`.

**3. Frontend** (http://localhost:5173), in a second terminal:

```
cd frontend
npm install
npm run dev
```

## Tests

```
cd backend
dotnet test
cd ../frontend
npm test
```

Backend tests need a running SQL Server and use a separate `ClaimsWorkbench_Tests` database. With Express, set `CLAIMS_TEST_CONNECTION` first. Stop the API before `dotnet test`.

## Key design decisions

- **Modular monolith:** a status change and its timeline event commit in one transaction ([ADR 0002](docs/adr/0002-modular-monolith.md)).
- **SQL Server:** `rowversion` gives optimistic concurrency. The API requires `If-Match` and returns 409 for a stale version ([ADR 0001](docs/adr/0001-stack-choice.md)).
- **Triage order in the database:** open, then overdue, priority, SLA date and exposure, so paging stays correct.
- **Status rules in one place:** the API returns the allowed next states and the UI only shows those.
- **Async repairer messages:** saved as Pending, sent by a background worker, retried up to three times, re-queued after a restart.
- **Exposure by currency:** amounts are not converted, to avoid inventing FX rates.
- **React with JavaScript** and a small `useApi` hook ([ADR 0003](docs/adr/0003-frontend-javascript.md)).

Assumption: the six markets are UK, Germany, France, Spain, Poland and Sweden. The brief does not name them.

## Failure handling

Errors use ProblemDetails. The UI keeps the last data when a refresh fails, offers retry, times out after 15 seconds and rolls back a refused status change.

## Known gaps and next steps

1. No authentication or roles. Timeline entries are attributed to the assigned adjuster.
2. The repairer integration is simulated (a message containing `[fail]` fails), and the worker is single-instance.
3. Documents are stored on local disk, checked by extension only, with no virus scan.
4. Reserve and paid amounts cannot be edited in the app.
5. Frontend tests cover only the status conflict and SLA labels, and there is no lint setup.
6. No market filter in the UI, and paging is offset-based.

## AI usage

Built with heavy AI assistance. What I asked, rejected and caught is in the [AI Working Journal](docs/AI_JOURNAL.md). Design notes are in [docs/DESIGN.md](docs/DESIGN.md).
