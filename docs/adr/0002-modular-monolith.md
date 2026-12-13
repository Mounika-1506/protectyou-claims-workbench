# ADR 0002: Modular monolith with an in-process background worker

- **Status:** Accepted

## Context

The brief asks whether the backend is one service or several, and which operations are synchronous or asynchronous. Two facts shape the answer:

- A status change and its timeline event must succeed or fail together.
- Messaging a repairer depends on a partner who may be slow or down, and must never block the adjuster.

## Decision

One ASP.NET Core API and one SQL Server database, organised in folders: `Domain`, `Infrastructure`, `Controllers` and `Dtos`. Controllers query the database directly, with no separate application layer.

Repairer messages are the only asynchronous path:

1. The API saves the message as **Pending** with its timeline event in one transaction and returns **202 Accepted**.
2. It signals a `BackgroundService` through a `Channel<T>`.
3. The worker sends through `IRepairerGateway` (simulated), marks it **Sent**, or retries and marks it **Failed** after three attempts.
4. The database row is the source of truth. Pending messages are re-queued on startup, and an adjuster can retry a Failed one.

Everything else is synchronous, because the adjuster needs an immediate and consistent result.

## Alternatives considered

| Option | Why not chosen |
|---|---|
| Microservices (claims, documents, messaging) | Distributed transactions would be needed for status change plus event. Adds deployment and failure modes for one team and one screen's worth of workflow. |
| Message broker (RabbitMQ, Azure Service Bus) | Right for production scale, but it adds infrastructure a reviewer must install. The database row plus a channel gives the same visible behaviour here. |
| Send repairer message synchronously | A slow or failing partner would freeze the adjuster's screen. |
| Hangfire or Quartz | A library to learn for one job. |
| Layered architecture (Application layer, repositories) | More files with little logic to put in them at this size. |

## Consequences

**Good**

- One transaction covers status change and event, so there is no half-written state.
- One process to run, debug and demo.
- Folder boundaries keep messaging and documents replaceable later. Messaging is the first candidate to extract: it is already asynchronous, talks to the partner through an interface (`IRepairerGateway`), and its database table works like an outbox.

**Trade-offs and limits**

- The worker is single-instance. Running several API instances would need a claim mechanism so two workers don't take the same row.
- Delivery is **at least once**. A crash between sending and saving the result could send a message twice. A real integration needs an idempotency key.
- Retry delays are in memory and are lost on restart. The startup re-queue covers this.
- Documents live on local disk, so the API is not stateless. Blob storage is a next step.
- Module boundaries are kept by convention (folders), not enforced by the compiler. I accept that for this scope.
- Without a separate application layer, business rules sit in controllers and domain classes. Status rules are kept in the domain so they stay unit-testable.

**Operational realities**

- *Latency:* the request returns once the row is saved. Partner speed does not affect the adjuster.
- *Errors:* a partner outage shows as Pending or Failed on the claim, with Retry.
- *Data freshness:* the UI polls a claim while a message is Pending, so the state changes on screen without a manual refresh.

## When to revisit

Split out messaging when delivery needs to scale independently, run on several instances, or integrate with a real partner API.
