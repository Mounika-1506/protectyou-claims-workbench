# ADR 0001: Backend and database stack

- **Status:** Accepted. The frontend choice in the first version of this ADR was replaced by [ADR 0003](0003-frontend-javascript.md).

## Context

The brief asks for a backend in C#/.NET or Java/Spring Boot, and a database I must justify. The system has to:

- stop two adjusters silently overwriting each other's status change;
- keep a status change and its timeline entry consistent;
- run locally for a reviewer with little setup.

## Decision

- **Backend:** ASP.NET Core Web API on **.NET 10** (long-term support), C#, Entity Framework Core.
- **Database:** **SQL Server**, using `rowversion` for optimistic concurrency.
- **Frontend:** React with JavaScript and Vite (see ADR 0003).
- **Contract:** REST with JSON. Errors use ProblemDetails. Status changes require `If-Match`.

## Alternatives considered

| Option | Why not chosen |
|---|---|
| Java / Spring Boot | Equally valid. .NET was chosen because it pairs naturally with SQL Server and the tooling was available on my machine. |
| .NET 8 | Out of support, so .NET 10 was installed instead. |
| SQLite | Simplest for a reviewer, but it has no native row version, so concurrency would need a hand-made version column. Tests on SQLite would also not exercise the real 409 path. |
| PostgreSQL | Good fit (`xmin` can be used for concurrency). Rejected only because SQL Server's `rowversion` is built in and the .NET tooling is closest to it. |
| Angular / Vue | Fine alternatives. Covered in ADR 0003. |
| GraphQL | The two screens need a small, fixed set of calls, so REST with a few purpose-shaped endpoints is simpler. |

## Consequences

**Good**

- A stale update fails in the database itself: the API returns **409**, which handles two simultaneous requests as well as sequential ones.
- A status change and its event commit in one transaction.
- Uses idiomatic, well-supported .NET libraries.

**Trade-offs**

- A reviewer needs a local SQL Server (Developer or Express). I considered a Docker compose file and dropped it because I could not test it. Mitigation: automatic migration and seed data on startup, and README instructions for a local instance.
- Windows Authentication in the default connection string suits Windows machines. Other setups must change it.
- Packages must stay on the SDK's major version. An unpinned install once pulled EF Core 11 and failed, so versions are pinned to `10.*`.

**Operational realities**

- *Latency:* reads are single queries with paging (`pageSize` capped at 100). Slow partner work is off the request path (ADR 0002).
- *Errors:* every failure returns a ProblemDetails response with a trace id and no stack trace.
- *Data freshness:* `ETag` / `If-Match` tells a client its copy is stale instead of letting it overwrite.
