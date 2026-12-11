# ADR 0001: Technology stack and database

Status: Accepted

## Context

The brief asks for a fullstack workbench that runs locally, with the backend in C#/.NET or Java/Spring Boot, and for the frontend and database to be my choice with justification. The claim domain needs reliable concurrent updates, because two adjusters may edit one claim.

## Decision

- **Backend:** C# / .NET 10 (LTS), ASP.NET Core Web API, EF Core 10.
- **Database:** SQL Server (Developer edition locally, SQL Server in Docker for reviewers).
- **Frontend:** React, TypeScript, Vite, TanStack Query.

## Alternatives considered

| Option | Why not |
|---|---|
| **SQLite** | Easiest for a reviewer, but has no native row versioning, so optimistic concurrency needs a manual workaround. Weaker match for a transactional insurance system |
| **PostgreSQL** | Strong production choice and free, but SQL Server pairs more naturally with EF Core `rowversion` and the .NET ecosystem I am using |
| **Java / Spring Boot** | Equally valid; I chose .NET because it lets me move faster |
| **Angular / Vue** | Fine alternatives; React has the largest ecosystem and TanStack Query fits this server-state-heavy UI |
| **.NET 8** | Out of support, so not appropriate for a new project |

## Consequences

- Reviewers need SQL Server, which is added friction. Mitigation: `docker-compose.yml`, auto-migration and seed data on startup, and README instructions for both Docker and a local instance.
- Concurrency control is simple and reliable through `rowversion`.
- Packages must be pinned to 10.x. NuGet's latest is 11.x, which does not support .NET 10.