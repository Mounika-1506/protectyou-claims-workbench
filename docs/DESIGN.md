# Design: ProtectYou Claims Workbench

## 1. Problem and the adjuster's workflow

Adjusters currently work from legacy screens, spreadsheets and email. They need one place to:

1. See **which claims need attention first** (caseload triage).
2. Open a claim and understand it quickly (claimant, policy, history, documents).
3. **Move the claim forward** (status changes, notes, documents).
4. **Contact partner repairers** without leaving the claim.
5. Know **how much money is at risk** (outstanding liability exposure).

The main design choices trace back to these five needs.

## 2. Scope and prioritisation

| Priority | Item |
|---|---|
| Must | Caseload list with filters, search, paging and sort; claim detail; validated status transitions; notes; dashboard with exposure; error handling; tests; README |
| Should | Document upload and removal; repairer messaging with async delivery and visible state |
| Could | SLA highlighting, optimistic status update (both built); exposure by market (not built) |
| Not now | Authentication and roles, claim intake, real repairer integration, blob storage, immutable audit, currency conversion |

Cuts are deliberate. If time runs short, I cut from the bottom of this table, never the tests, README or journal.

## 3. Architecture

A **modular monolith**: one ASP.NET Core API, one SQL Server database, one React single-page app. See ADR 0002.

```
React SPA (Vite) --HTTP/JSON--> ASP.NET Core API --EF Core--> SQL Server
                                   |-- Claims (list, detail, status, notes)
                                   |-- Documents (files on local disk)
                                   |-- Messaging (queue + background worker)
                                   '-- Dashboard (read-only aggregates)
```

The backend is one project with folders: `Domain` (entities, status and exposure rules), `Infrastructure` (EF Core, messaging, health check), `Controllers` and `Dtos`. Controllers query the database directly, with no separate application layer, which is enough at this size. Responses are DTOs, never entities.

## 4. Domain model

| Entity | Key fields | Notes |
|---|---|---|
| **Adjuster** | Id, Name, Email | Owns a caseload |
| **Claimant** | Id, Name, Email, Phone | |
| **Policy** | Id, PolicyNumber, Type (Motor/Property), Market, CoverageLimit, Currency | Market is one of six |
| **Claim** | Id, ClaimNumber, PolicyId, ClaimantId, AdjusterId, Type, Status, Priority, LossDate, ReportedDate, SlaDueDate, Description, ReserveAmount, PaidAmount, Currency, RowVersion | Aggregate root |
| **ClaimEvent** | Id, ClaimId, Type, Text, ActorName, CreatedAt | One timeline: notes, status changes, document uploads and removals, messages |
| **ClaimDocument** | Id, ClaimId, FileName, ContentType, SizeBytes, StoragePath, UploadedAt | Details in the database, file on disk |
| **RepairerMessage** | Id, ClaimId, RepairerName, Body, Status (Pending/Sent/Failed), Attempts, LastError, CreatedAt, SentAt | Also acts as the queue (section 8) |

A Claim has one Policy, one Claimant and one Adjuster, and many events, documents and messages. A single timeline lets the adjuster read one history instead of several tabs.

## 5. Status lifecycle

| From | Allowed next |
|---|---|
| New | UnderReview |
| UnderReview | AwaitingDocuments, Approved, Rejected |
| AwaitingDocuments | UnderReview |
| Approved | Settled |
| Rejected | Closed |
| Settled | Closed |
| Closed | (terminal) |

The rules live in one place in the **domain layer**, so they are unit-testable and the API cannot bypass them. An invalid transition returns 422 with the allowed next states. The UI offers only the moves the API returns. The progress steps on the claim page are a display-only list.

## 6. Liability exposure

- `OutstandingExposure = max(ReserveAmount - PaidAmount, 0)`, computed and not stored, so it cannot drift.
- Rejected, Settled and Closed claims count as zero.
- A database constraint stops paid exceeding reserve. There is no payment screen.
- Amounts use `decimal`, never floating point.
- The dashboard **groups exposure by currency** and does not convert, because converting needs FX rates and a date policy I would be inventing.

## 7. API contract

REST with JSON under `/api`. Errors use `ProblemDetails`.

| Method | Path | Purpose |
|---|---|---|
| GET | `/api/claims` | Caseload. Query: `status`, `adjusterId`, `priority`, `market`, `search`, `sort`, `page`, `pageSize` |
| GET | `/api/claims/{id}` | Detail with policy, claimant, timeline, documents, messages and `allowedTransitions`. Returns an `ETag` |
| PATCH | `/api/claims/{id}/status` | Body `{ "status": "..." }`. Requires `If-Match` |
| POST | `/api/claims/{id}/notes` | Add a note |
| POST | `/api/claims/{id}/documents` | Upload (PDF, PNG, JPG or DOCX, up to 10 MB) |
| GET | `/api/claims/{id}/documents/{docId}` | Download |
| DELETE | `/api/claims/{id}/documents/{docId}` | Remove and record it in the timeline |
| POST | `/api/claims/{id}/repairer-messages` | Returns **202 Accepted**, status Pending |
| POST | `/api/claims/{id}/repairer-messages/{messageId}/retry` | Retry a Failed message |
| GET | `/api/dashboard/summary` | Counts by status, overdue count, exposure by currency |
| GET | `/api/adjusters` | Adjuster filter |
| GET | `/health` | API and database check |

Default sort is triage order: **open claims first, then overdue, priority, SLA due date and exposure**. It runs in the database, so it stays correct across pages. Paging is offset-based with `pageSize` capped at 100.

## 8. Sync versus async

| Operation | Mode | Why |
|---|---|---|
| Reads, status change, notes | Synchronous | The adjuster needs an immediate, consistent result |
| Document upload and removal | Synchronous | Small files, and the user needs confirmation |
| Repairer message | **Asynchronous** | A slow or failing partner must not block the adjuster |

The API saves the message as Pending together with its timeline event, then signals a `BackgroundService` through a `Channel<T>`. The worker sends through `IRepairerGateway` (simulated here), and marks it Sent, or retries with a short delay and marks it Failed after three attempts. The database row is the source of truth, so Pending messages are re-queued after a restart. Delivery is at least once: a crash between sending and saving could send a message twice.

## 9. Failure handling

| Risk | Handling |
|---|---|
| **Concurrent edits** | `rowversion` exposed as `ETag`. A status change needs `If-Match`; a mismatch returns **409**, and the UI reloads the claim and warns the adjuster. Notes and documents only add or remove their own records |
| **Partial writes** | A status change and its event are one transaction. Upload saves the file first and deletes it if the row fails. Removal deletes the row first, then the file. A leftover file is harmless, a row without a file is not |
| **Stale data** | The UI reloads when the window regains focus, and the caseload has Refresh and a last-updated time |
| **Slow responses** | Loading placeholders, a 15-second timeout, one retry for failed reads, repairer work off the request path |
| **Partner outage** | Messages stay visible as Pending or Failed |
| **Bad input** | 400 invalid fields, 404 unknown id, 413 file too large, 415 file type, 422 invalid transition, 428 missing `If-Match` |
| **Unexpected errors** | ProblemDetails with a trace id and no stack trace |

## 10. Frontend design

- **React with JavaScript and Vite.** An internal, interactive tool needs no server rendering. See ADR 0003.
- **State:** server data is loaded by a `useApi` hook, filters live in the URL so a view can be bookmarked, and form input stays in the component. No global store.
- **Screens:** (1) caseload with summary tiles, search, filters and table; (2) claim page with progress, three actions (status, document, repairer message), documents, messages, notes and timeline.
- **UX choices:** the list comes first because triage is the first task; a claim gets its own page and link; only valid moves are offered, to prevent mistakes; a status change shows at once and rolls back if refused.

## 11. Testing strategy

- **Unit (backend):** status transitions and exposure calculation.
- **Integration:** `WebApplicationFactory` against real SQL Server: list, triage order, 409 (including simultaneous requests), 422, 428, notes, upload and removal, message delivery and failure, dashboard, health.
- **Frontend:** status conflict and rollback, caseload error and empty states, SLA labels.
- **Not covered:** end-to-end browser tests.

## 12. Known gaps (next steps, in order)

1. Authentication and roles, including approval limits.
2. Keep removed documents and make the audit trail immutable.
3. Blob storage with virus scanning and content checks.
4. Real repairer integration with protection against duplicate sends.
5. Claim intake and payment handling.
6. Sorting by exposure compares raw amounts across currencies; convert or group.
7. Keyset paging for large caseloads.
8. End-to-end tests, structured logs and metrics.