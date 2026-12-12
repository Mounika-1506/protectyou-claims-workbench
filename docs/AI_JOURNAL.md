# AI Working Journal

This is a running log of how I used AI on this project: what I asked, what I accepted, what I changed or rejected, and where the AI was wrong.

## 2026-12-11 Environment setup and stack choice

- **Prompt/intent:** I gave the AI the assessment brief and asked for a step-by-step plan, including all installations, to build the Claims Workbench.
- **What AI gave me:** A plan using .NET (C#), React with Vite and TypeScript, and SQLite, plus a time budget, API list and design outline.
- **What I accepted / changed / rejected, and WHY:**
  - **Changed the database from SQLite to SQL Server (Developer edition).** SQL Server is the usual pairing for a .NET insurance backend, and its `rowversion` column gives native optimistic concurrency, which I need to return a 409 when two adjusters edit the same claim. SQLite would have needed a workaround for that. I accepted the AI's warning that this adds setup friction for a reviewer, so I will add a `docker-compose.yml`, auto-migration and seed data on startup, and document the trade-off in an ADR.
  - **Accepted** the modular monolith, REST and TanStack Query approach, because microservices would be over-engineering for this scope.
  - **Kept the repo private,** as the brief prefers, after the AI said public would also be allowed.
- **Where AI was wrong:**
  - It first said .NET 8 was fine. .NET 8 is out of support, so I installed .NET 10 instead.
  - It suggested Node 22 or 24 LTS, but my machine had Node 20.14.0, which is too old for current Vite. `winget upgrade` could not upgrade it because it was not installed through winget, so I did a fresh install (now Node 26.15.0, which is a Current release, not LTS).
  - Its instructions did not mention that PowerShell blocks `npm` by default. I fixed it with `Set-ExecutionPolicy -Scope CurrentUser -ExecutionPolicy RemoteSigned`.
  - I made a mistake of my own too: I first used the wrong GitHub username in the clone URL. The clone then failed once because I dismissed the credential popup. I retried and signed in through the browser.
- **Time saved or lost:** Saved time on planning and on getting the plan and commands in one place. Lost roughly an hour on tooling issues (Node upgrade, PowerShell policy, GitHub sign-in) that were not covered in the first plan.

## 2026-12-11 Design document

- **Prompt/intent:** Asked the AI to write the design doc and ADRs before any code.
- **What AI gave me:** Entity list, status lifecycle, API list, concurrency and failure handling, and a monolith decision.
- **What I accepted / changed / rejected, and WHY:**
  - Accepted the single-service monolith, because microservices would break atomic status-plus-timeline updates and slow local setup.
  - <Write one thing you changed or challenged, e.g. a status transition you altered, or a feature you cut.>
- **Where AI was wrong:** My first plan listed an `OutstandingExposure` figure without addressing currencies; the design now groups by currency instead of summing across markets.

## 2026-12-11 Entities, rules and DbContext

- **Prompt/intent:** Generate entities, the status state machine, DbContext and seed data from the design doc.
- **What AI gave me:** Domain classes, a transition table, a DbContext and a seeder.
- **What I accepted / changed / rejected, and WHY:**
  - Kept exposure as a computed property, not a stored column, so it cannot drift.
  - Added a DB check constraint (paid <= reserve) so the rule holds even if application code is bypassed.
  - Stored enums as strings so the data is readable in SSMS.
  - <Add one thing you changed, e.g. a market, a status rule, or a seed value.>
- **Where AI was wrong / caught:** Startup migrate-and-seed in Program.cs would run during `dotnet ef migrations add` and crash on the missing tables. Added an IDesignTimeDbContextFactory so the EF tools skip Program.cs. The brief did not name the six markets, so I assumed them and documented it.

## 2026-12-12 List and detail endpoints, API docs

- **Prompt/intent:** Build the caseload list and claim detail endpoints, and a way to browse the API.
- **What AI gave me:** A controller with filters, paging, a triage sort done in SQL, an ETag on detail, and later a Scalar API reference.
- **What I accepted / changed / rejected, and WHY:**
  - Kept triage sorting in the database, because sorting in the browser gives wrong results once the caseload spans several pages.
  - Used Scalar over the template's bare OpenAPI document so the contract can be browsed and demoed.
  - <Add one change you made yourself.>
- **Where AI was wrong:**
  - The plan never mentioned that the .NET 10 template has no Swagger UI, so I asked where it was.
  - The `Program.cs` snippet left out a `using`, which caused build error CS0246.
  - Telling me to create files with `New-Item` and run from the wrong folder led to empty files and a 404 on `/api/claims`. I found it by checking file sizes.
  - Priority is stored as text, so a plain sort would put Critical, High, Low, Medium. I mapped it to a numeric rank. Exposure is a computed property EF cannot translate, so the rule is repeated in the query and needs a test.