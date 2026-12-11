# ADR 0001: Technology stack

Status: Draft

## Decision

.NET 10 Web API, SQL Server, React with TypeScript and Vite.

## Alternatives considered

- **SQLite:** zero setup for a reviewer, but there is no native row versioning for optimistic concurrency.
- **PostgreSQL:** a good production choice, but SQL Server pairs better with .NET and EF Core `rowversion`.

## Consequences

SQL Server needs to be installed or run in Docker, so I will provide a `docker-compose.yml` and auto-migrate and seed on startup.

To be completed as the design firms up.