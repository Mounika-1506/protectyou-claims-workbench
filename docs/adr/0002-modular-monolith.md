# ADR 0002: Modular monolith, not microservices

Status: Accepted

## Context

The brief asks whether the backend is one service or several. The domain has natural modules: claims, documents, messaging and dashboard.

## Decision

One deployable ASP.NET Core API with clear module boundaries and layers (Domain, Application, Infrastructure, Api).

## Alternatives considered

- **Microservices (claims, documents, messaging as separate services):** adds network calls, distributed transactions, and deployment and local-run complexity. The brief requires one-command local running, and a status change plus its timeline event must be atomic. A single database transaction gives that for free.

## Consequences

- Simpler to run, test and reason about.
- The messaging module is the first candidate to extract, because it is already asynchronous and talks to a partner through an interface (`IRepairerGateway`). The outbox-style table makes that extraction straightforward.
- Module boundaries are enforced by convention, not by the compiler. I accept that for this scope.