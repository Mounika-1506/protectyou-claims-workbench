# Design: ProtectYou Claims Workbench

## 1. Problem and the adjuster's workflow

Adjusters currently work from legacy screens, spreadsheets and email. They need one place to:

1. See **which claims need attention first** (caseload triage).
2. Open a claim and understand it quickly (claimant, policy, history, documents).
3. **Move the claim forward** (status changes, notes, documents).
4. **Contact partner repairers** without leaving the claim.
5. Know **how much money is at risk** (outstanding liability exposure).

Every design choice below traces back to one of these five needs.

## 2. Scope and prioritisation

| Priority | Item |
|---|---|
| Must | Caseload list with filters, search, paging and sort; claim detail; validated status transitions; notes; dashboard with exposure; error handling; tests; README |
| Should | Document upload; repairer messaging with async delivery and visible state |
| Could | Exposure by market, SLA colouring, optimistic UI |
| Not now | Authentication/RBAC, real email or repairer integration, blob storage, audit immutability, multi-currency conversion |

Cuts are deliberate. If time runs short, I cut from the bottom of this table, never the tests, README or journal.

## 3. Architecture

A **modular monolith**: one ASP.NET Core API, one SQL Server database, one React single-page app. See ADR 0002.

```
React SPA (Vite) --HTTP/JSON--> ASP.NET Core API --EF Core--> SQL Server
                                   |-- Claims module (claims, notes, status rules)
                                   |-- Documents module (files on local disk)
                                   |-- Messaging module (queue + background worker)
                                   '-- Dashboard module (read-only aggregates)
```

Backend layout: `Domain` (entities, status rules), `Application` (use cases), `Infrastructure` (EF Core, file storage, repairer gateway), `Api` (controllers, DTOs). Controllers never expose entities directly, only DTOs.

## 4. Domain model

| Entity | Key fields | Notes |
|---|---|---|
| **Adjuster** | Id, Name, Email | Owns a caseload |
| **Claimant** | Id, Name, Email, Phone | |
| **Policy** | Id, PolicyNumber, Type (Motor/Property), Market, CoverageLimit, Currency | Market is one of the six markets |
| **Claim** | Id, ClaimNumber, PolicyId, ClaimantId, AdjusterId, Type, Status, Priority, LossDate, ReportedDate, SlaDueDate, Description, ReserveAmount, PaidAmount, Currency, RowVersion | Aggregate root |
| **ClaimEvent** | Id, ClaimId, Type, Text, ActorId, CreatedAt | One timeline: notes, status changes, uploads, messages |
| **ClaimDocument** | Id, ClaimId, FileName, ContentType, SizeBytes, StoragePath, UploadedAt | Metadata in DB, bytes on disk |
| **RepairerMessage** | Id, ClaimId, RepairerName, Body, Status (Pending/Sent/Failed), Attempts, LastError, CreatedAt, SentAt | Doubles as the queue (see section 7) |

Relationships: a Claim has one Policy, one Claimant, one Adjuster, and many ClaimEvents, Documents and RepairerMessages.

Notes and status changes share one `ClaimEvent` timeline so the adjuster reads one chronological history instead of several tabs.

## 5. Status lifecycle

```
New -> UnderReview -> Approved -> Settled -> Closed
          |  ^           
          v  |           
   AwaitingDocuments     UnderReview -> Rejected -> Closed
```

| From | Allowed next |
|---|---|
| New | UnderReview |
| UnderReview | AwaitingDocuments, Approved, Rejected |
| AwaitingDocuments | UnderReview |
| Approved | Settled |
| Rejected | Closed |
| Settled | Closed |
| Closed | (terminal) |

The rules live in the **domain layer** as a single pure function, so they are unit-testable and the API cannot bypass them. An invalid transition returns 422 with the allowed next states. The UI asks the API which transitions are valid, so the rules are not duplicated in the frontend.

## 6. Liability exposure

- `OutstandingExposure = max(ReserveAmount - PaidAmount, 0)`, computed, not stored, so it cannot drift.
- Rejected, Settled and Closed claims count as zero exposure.
- Payments cannot exceed the reserve; an over-payment is rejected with a validation error.
- Amounts use `decimal(18,2)`, never floating point.
- Each claim carries its own currency. The dashboard **groups exposure by currency** and does not convert, because converting needs FX rates and a date policy that I would be inventing.

## 7. API contract

REST over JSON, versioned under `/api`. Errors use RFC 7807 `ProblemDetails`.

| Method | Path | Purpose |
|---|---|---|
| GET | `/api/claims` | Caseload. Query: `status`, `adjusterId`, `priority`, `market`, `search`, `sort`, `page`, `pageSize` |
| GET | `/api/claims/{id}` | Detail incl. policy, claimant, timeline, documents, messages, `allowedTransitions`. Returns an `ETag` |
| PATCH | `/api/claims/{id}/status` | Body `{ "status": "..." }`. Requires `If-Match` |
| POST | `/api/claims/{id}/notes` | Add a note |
| POST | `/api/claims/{id}/documents` | Multipart upload |
| GET | `/api/claims/{id}/documents/{docId}` | Download |
| POST | `/api/claims/{id}/repairer-messages` | Returns **202 Accepted** with status Pending |
| POST | `/api/claims/{id}/repairer-messages/{msgId}/retry` | Retry a Failed message |
| GET | `/api/dashboard/summary` | Counts by status, overdue count, exposure by currency |
| GET | `/api/adjusters` | For the assignee filter |
| GET | `/health` | Liveness and database check |

Default caseload sort is triage order: **overdue first, then priority, then SLA due date, then exposure descending**. This answers "I have 80 claims, which do I look at first?" in the database, not in the browser.

Paging is offset-based with `pageSize` capped at 100. Keyset paging would be better at very large scale (see gaps).

## 8. Sync versus async

| Operation | Mode | Why |
|---|---|---|
| Status change, notes, reads | Synchronous | The adjuster needs an immediate, consistent result |
| Document upload | Synchronous | Small files, and the user needs confirmation it was stored |
| Repairer message | **Asynchronous** | The partner system is slow or unreliable and must not block the adjuster |

Repairer messaging works like an outbox. The API saves a `RepairerMessage` row as Pending in the same transaction as the timeline event, then signals a `BackgroundService` through a `Channel<T>`. The worker sends through an `IRepairerGateway` (a simulated implementation here), marks the row Sent, or retries with backoff and finally marks it Failed. Because the row is the source of truth and the channel is only a wake-up signal, a restart loses nothing: on startup the worker re-queues all Pending rows. The UI shows Pending, Sent or Failed and offers Retry.

## 9. Failure handling

| Risk | Handling |
|---|---|
| **Concurrent edits** | `rowversion` column on Claim, exposed as `ETag`. Update requires `If-Match`. A mismatch returns **409**, and the UI prompts the adjuster to reload |
| **Partial writes** | Status change plus its timeline event happen in one transaction. For uploads, write the file first, then the database row; if the row fails, delete the file. Orphan files are acceptable and cleanable, dangling DB rows are not |
| **Stale data** | TanStack Query caches with a short stale time, refetches on window focus, and shows "last updated" time |
| **Slow responses** | Loading skeletons, request timeouts, repairer work off the request path |
| **Partner outage** | Messages stay Pending or Failed and visible, never silently lost |
| **Bad input** | Validation returns 400 with field errors; invalid transitions 422; unknown id 404; missing `If-Match` 428 |
| **Unexpected errors** | Global handler returns ProblemDetails with a trace id and no stack trace |

## 10. Frontend design

- **React + TypeScript + Vite.** The workbench is a data-heavy, interactive single-page tool behind a login in real life, so SEO and server rendering are irrelevant, and Vite gives the fastest local start.
- **State management:** nearly all state is *server state*, so **TanStack Query** handles caching, refetching, loading and error states. UI-only state (open panel, filter inputs) stays in component state and URL query params. Filters live in the URL so a filtered caseload can be bookmarked and shared. No global store such as Redux, since there is nothing for it to own.
- **Status change** uses an optimistic update with rollback on 409 or 422.
- **Screens:** (1) caseload list with a dashboard strip on top; (2) claim detail with summary, policy and claimant, timeline, documents, status actions that show only valid next states; (3) repairer message panel with delivery state.
- **UX states handled:** loading, empty, error with retry, stale-data indicator, 409 conflict prompt.

## 11. Testing strategy

- **Unit:** status transition rules, exposure calculation (many cases, fast).
- **Integration:** `WebApplicationFactory` tests against the real API for list filtering, status change with ETag (success, 409, 422) and repairer message acceptance.
- **Frontend:** component tests for status button logic and list rendering.

## 12. Known gaps (next steps, in order)

1. Authentication and role-based access (adjusters see only their market or caseload).
2. Real repairer integration, plus a durable broker (e.g. a message queue) if volume grows.
3. Blob storage with virus scanning for documents.
4. Immutable audit log.
5. Keyset paging and read-optimised queries for large caseloads.
6. Multi-currency conversion for portfolio exposure.
7. End-to-end tests and observability (structured logs, metrics).