# ProtectYou Claims Workbench

A workbench for claims adjusters: triage the caseload, review a claim, change its status, add notes, attach or remove documents, message repairers and see outstanding exposure.

It has two screens: the **caseload** (summary tiles, search, filters, claims table) and the **claim page** (progress, actions, documents, messages, timeline).

**Stack:** C# / .NET 10 Web API, Entity Framework Core, SQL Server, React with JavaScript (Vite, React Router).

## Run locally

Prerequisites: .NET SDK 10, Node.js 22.12 or later, and SQL Server (Developer or Express).

### 1. Database

The connection string in `backend/Claims.Api/appsettings.json` uses `localhost` with Windows Authentication. For Express, change the server to `localhost\SQLEXPRESS`. The database is created, migrated and filled with sample data when the API starts.

### 2. API (http://localhost:5030)

```
cd backend/Claims.Api
dotnet run
```

API docs: http://localhost:5030/scalar/v1 (Development only). Health check: http://localhost:5030/health

### 3. Frontend (http://localhost:5173)

In a second terminal:

```
cd frontend
npm install
npm run dev
```

## Tests

Stop the API first. From the repository root:

```
cd backend
dotnet test
cd ../frontend
npm test
```

Backend tests need a running SQL Server and use a separate `ClaimsWorkbench_Tests` database. For Express, set the connection string first (PowerShell):

```powershell
$env:CLAIMS_TEST_CONNECTION = "Server=localhost\SQLEXPRESS;Database=ClaimsWorkbench_Tests;Trusted_Connection=True;TrustServerCertificate=True"
```

## Adjuster workflow and UX choices

| The adjuster needs to | The workbench does |
|---|---|
| Know what to work on first | Triage sort, SLA countdown, priority, summary tiles |
| Understand a claim quickly | One claim page with policy, claimant, documents, messages and a single timeline |
| Move it forward safely | Offers only valid next statuses and warns if someone else changed the claim |
| Contact repairers without waiting | Sends in the background and shows Pending, Sent or Failed |
| Know the money at risk | Outstanding exposure per claim and per currency |

## Domain model and API contract

**Entities:** Claim, Claimant, Policy, Adjuster, ClaimEvent (timeline), ClaimDocument, RepairerMessage.

**API:** REST with JSON. It covers the claim list and detail, status change (`If-Match`), notes, documents, repairer messages with retry, dashboard summary and adjusters. It was defined around the two screens above. Full list in [docs/DESIGN.md](docs/DESIGN.md) and in Scalar.

## Technology choices

| Choice | Why | Alternative not chosen |
|---|---|---|
| .NET 10 Web API | Long-term support release, typed backend | Java / Spring Boot |
| SQL Server | Transactions and `rowversion` concurrency | SQLite (simpler to set up, no native row version), PostgreSQL |
| React with JavaScript | Interactive screens, and a language I can explain and debug | TypeScript (type safety), Angular, Vue |
| `useApi` hook | Two screens need loading, errors, cancel and refresh only | TanStack Query (caching), Redux |
| Background worker with database rows | A slow repairer never blocks the adjuster | Synchronous send, or a message broker |

**State management:** server data comes from `useApi`, filters live in the URL, and form input stays in the component.

## Testing

- **Unit:** status transition rules and exposure calculation.
- **Integration:** API tests against a real SQL Server, including 409, 422, 428, simultaneous updates, uploads and the message worker.
- **Frontend:** component tests for the status conflict and the caseload error and empty states, plus a test for SLA labels.
- **Not covered:** end-to-end browser tests.

## Key design decisions

- **Modular monolith:** a status change and its timeline event are saved in one transaction ([ADR 0002](docs/adr/0002-modular-monolith.md)).
- **SQL Server:** `rowversion` gives optimistic concurrency. The API requires `If-Match` and returns 409 for a stale version ([ADR 0001](docs/adr/0001-stack-choice.md)).
- **Triage order in the database:** open claims first, then overdue, priority, SLA date and exposure, so paging stays correct.
- **Status rules on the server:** the API enforces them and returns the allowed next states, and the UI only offers those. The progress steps on the claim page are for display only.
- **Async repairer messages:** saved as Pending and sent by a background worker, with up to three attempts. Pending messages are re-queued after a restart.
- **Exposure by currency:** totals are not converted, to avoid inventing FX rates.
- **React with JavaScript** and a small `useApi` hook ([ADR 0003](docs/adr/0003-frontend-javascript.md)).

Assumption: the six markets are UK, Germany, France, Spain, Poland and Sweden. The brief does not name them.

## Failure handling, latency and data freshness

- The API returns errors as ProblemDetails.
- The UI keeps the last data when a refresh fails and offers retry.
- Requests time out after 15 seconds, and failed reads are retried once.
- A status change shows at once and is rolled back, with a message, if the server refuses it.
- The screen reloads when the adjuster returns to the window, and the caseload shows when it was last updated.
- Uploads save the file before the database row, and remove the file if the row fails.

## Known gaps and next steps

In the order I would tackle them:

1. No authentication or roles, so there is no separate approver or approval limit. Timeline entries are attributed to the assigned adjuster.
2. Removing a document deletes it permanently. A real system should keep it for audit.
3. Documents are stored on local disk, checked by file extension only, with no virus scan.
4. The repairer integration is simulated (a message containing `[fail]` fails), and there is a single worker.
5. No claim intake screen, and reserve and paid amounts cannot be edited.
6. Sorting by exposure compares raw amounts across different currencies.
7. Frontend tests cover only the status conflict, SLA labels and caseload error and empty states, and there is no lint setup.
8. No market filter in the UI, and paging is offset-based.

## AI usage

Built with heavy AI assistance. What I asked, rejected and caught is in the [AI Working Journal](docs/AI_JOURNAL.md). Design notes are in [docs/DESIGN.md](docs/DESIGN.md).