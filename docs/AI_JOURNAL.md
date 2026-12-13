# AI Working Journal

This is a running log of how I used AI on this project: what I asked, what I accepted, what I changed or rejected, and where the AI was wrong.

AI wrote most of the code and document drafts. My part was choosing the stack, giving direction, running and testing each step, reporting failures and rejecting what did not suit me. I know React and JavaScript; C# was new to me. Where an entry says something was kept or accepted, the idea was usually the AI's.

## 2026-12-11 Environment setup and stack choice

- **Prompt/intent:** I gave the AI the assessment brief and asked for a step-by-step plan, including all installations, to build the Claims Workbench.
- **What AI gave me:** A plan using .NET (C#), React with Vite and TypeScript, and SQLite, plus a time budget, API list and design outline.
- **What I accepted / changed / rejected, and WHY:**
  - **Changed the database from SQLite to SQL Server (Developer edition).** SQL Server is the usual pairing for a .NET insurance backend, and its `rowversion` column gives native optimistic concurrency, which I need to return a 409 when two adjusters edit the same claim. SQLite would have needed a workaround for that. I accepted the AI's warning that this adds setup friction for a reviewer, so I planned a `docker-compose.yml`, auto-migration and seed data on startup, and documented the trade-off in an ADR. The Docker file was later dropped (see the "Dropped the Docker setup" entry).
  - **Accepted** the modular monolith, REST and TanStack Query approach, because microservices would be over-engineering for this scope.
  - **Kept the repo private,** as the brief prefers, after the AI said public would also be allowed.
- **Where AI was wrong:**
  - It first said .NET 8 was fine. .NET 8 is out of support, so I installed .NET 10 instead.
  - It suggested Node 22 or 24 LTS, but my machine had Node 20.14.0, which is too old for current Vite. `winget upgrade` could not upgrade it because it was not installed through winget, so I did a fresh install (now Node 26.15.0, which is a Current release, not LTS).
  - Its instructions did not mention that PowerShell blocks `npm` by default. I fixed it with `Set-ExecutionPolicy -Scope CurrentUser -ExecutionPolicy RemoteSigned`.
  - I made a mistake of my own too: I first used the wrong GitHub username in the clone URL. The clone then failed once because I dismissed the credential popup. I retried and signed in through the browser.
- **Time saved or lost:** Saved time on planning and on getting the plan and commands in one place. Lost roughly an hour on tooling issues (Node upgrade, PowerShell policy, GitHub sign-in) that were not covered in the first plan.

## 2026-12-11 Backend scaffold: package version mismatch

- **Prompt/intent:** Add the EF Core SQL Server, EF Design and Mvc.Testing packages to the .NET 10 projects.
- **What AI gave me:** Plain `dotnet add package` commands with no version.
- **What I accepted / changed / rejected, and WHY:** Rejected the unpinned commands once they failed, and pinned every package and the `dotnet-ef` tool to `10.*` so they match the SDK.
- **Where AI was wrong:** NuGet picked 11.0.1, which needs .NET 11, and the installs failed with NU1202. `dotnet build` still said "Build succeeded", which hid the failure. The AI had told me to keep packages on the SDK's major version but did not put that in the commands. `dotnet-ef` had the same 11.x problem.
- **Time saved or lost:** About 10 minutes lost.

## 2026-12-11 Design document

- **Prompt/intent:** Asked the AI to write the design doc and ADRs before any code.
- **What AI gave me:** Entity list, status lifecycle, API list, concurrency and failure handling, and a monolith decision.
- **What I accepted / changed / rejected, and WHY:**
  - Did not accept the monolith on trust. I asked the AI to justify it. Its reasons (a status change and its timeline event must be atomic, and the brief needs a simple local run) matched my own reasoning, so I kept it and recorded it in ADR 0002.
  - Accepted the status lifecycle the AI proposed, where every status has a way forward except Closed.
- **Where AI was wrong:** My first plan listed an `OutstandingExposure` figure without addressing currencies; the design now groups by currency instead of summing across markets.
- **Time saved or lost:** Saved time on structure and wording. About 30 minutes, which matches the plan.

## 2026-12-11 Entities, rules and DbContext

- **Prompt/intent:** Generate entities, the status state machine, DbContext and seed data from the design doc.
- **What AI gave me:** Domain classes, a transition table, a DbContext and a seeder.
- **What I accepted / changed / rejected, and WHY:**
  - AI proposed exposure as a computed property. I accepted it because it cannot drift.
  - AI proposed a DB check constraint (paid <= reserve), which I accepted so the rule holds even if application code is bypassed.
  - AI proposed storing enums as strings so the data is readable in SSMS.
  - The brief does not name the six markets. I kept the AI's assumed list (UK, Germany, France, Spain, Poland, Sweden) and will state the assumption in the README rather than pretend it came from the brief.
- **Where AI was wrong / caught:** Startup migrate-and-seed in Program.cs would run during `dotnet ef migrations add` and crash on the missing tables. The AI added an IDesignTimeDbContextFactory so the EF tools skip Program.cs.
- **Time saved or lost:** Saved about an hour of typing boilerplate. Lost some time on the empty-folder and wrong-directory mistakes below.

## 2026-12-12 List and detail endpoints, API docs

- **Prompt/intent:** Build the caseload list and claim detail endpoints, and a way to browse the API.
- **What AI gave me:** A controller with filters, paging, a triage sort done in SQL, an ETag on detail, and later a Scalar API reference.
- **What I accepted / changed / rejected, and WHY:**
  - Kept triage sorting in the database, because sorting in the browser gives wrong results once the caseload spans several pages.
  - Questioned the AI's choice of Scalar ("but why Scalar?"). The answer was that the .NET 10 template dropped Swagger UI and Swashbuckle lags new .NET releases, which is the same kind of version risk I hit with EF 11.x. I kept Scalar because I need a browsable page to demo PATCH requests, and noted that it can be removed without affecting anything else.
- **Where AI was wrong:**
  - The plan never mentioned that the .NET 10 template has no Swagger UI, so I asked where it was.
  - The `Program.cs` snippet left out a `using`, which caused build error CS0246.
  - Telling me to create files with `New-Item` and to run commands without saying which folder led to empty files and a 404 on `/api/claims`. I found it by checking file sizes with `dir`.
  - Priority is stored as text, so a plain sort would put Critical, High, Low, Medium. The AI mapped it to a numeric rank. Exposure is a computed property EF cannot translate, so the rule is repeated in the query and needs a test.
- **Time saved or lost:** The endpoints themselves were fast. About 30 minutes lost to empty files, wrong working directory and a missing `using`.

## 2026-12-12 Status transition endpoint

- **Prompt/intent:** Validated status change that is safe under concurrent edits.
- **What AI gave me:** PATCH endpoint with If-Match, 428/409/422, and a timeline event saved with the change.
- **What I accepted / changed / rejected, and WHY:**
  - AI proposed requiring If-Match (428 without it). I accepted because an optional header lets a client silently overwrite someone else's change.
  - AI proposed 422 for an invalid transition and 409 only for stale versions, so the UI can tell "reload" apart from "not allowed".
- **Where AI was wrong / caught:** AI explained that comparing versions only in memory would let two simultaneous requests both pass, so its code also makes the UPDATE itself check the RowVersion, and catches DbUpdateConcurrencyException. A DTO was missing from the file I pasted, which gave build error CS0246 until I added it. No authentication exists yet, so the timeline attributes changes to the assigned adjuster, which is wrong if a colleague makes the change. Listed as a known gap.
- **Time saved or lost:** About 15 minutes, mostly the missing DTO.

## 2026-12-12 Notes, documents, async repairer messaging

- **Prompt/intent:** Add notes, document upload, and repairer messaging that never blocks the adjuster.
- **What AI gave me:** Three controllers and a Channel + BackgroundService worker.
- **What I accepted / changed / rejected, and WHY:**
  - Kept the database row as the source of truth and the channel as only a wake-up signal, so a restart loses nothing.
  - Stored uploads under generated names with a type allowlist and a 10 MB cap, never using the client's filename for the path.
- **Where AI was wrong / caught:** The instructions told me to create a file in `Infrastructure/Messaging` without saying the folder had to be created first, so I could not find the file. Known limits: retry timing is a fire-and-forget delay lost on restart (the startup re-queue covers it), the worker is single-instance, and the gateway is simulated.

## 2026-12-12 Dashboard, error handling, CORS, health

- **Prompt/intent:** Add the portfolio summary, one consistent error format, CORS for the Vite dev server, and a health endpoint.
- **What AI gave me:** A dashboard controller, ProblemDetails middleware, a CORS policy and a health check.
- **What I accepted / changed / rejected, and WHY:**
  - Kept exposure grouped by currency and not summed across markets, because converting needs FX rates and a date policy I would be inventing.
  - Exposed the `ETag` header in CORS. Without it the browser cannot read the version and every status change would fail on If-Match.
  - Wrote the database health check by hand instead of adding the EF health-check package, to avoid another .NET 10 versus 11 package mismatch like the earlier NU1202.
- **Where AI was wrong / caught:** The CORS check told me to run `curl` without saying the API had to be running in a separate terminal. I ran it after the app had shut down and got "Failed to connect to localhost:5030". The AI explained that the server was stopped, and I then ran the API in one terminal and `curl` in a second. This is the same pattern as earlier: the instructions skipped an environment detail that I only found by reading the error.
- **Time saved or lost:** About 25 minutes in total. The code was quick to add, and a few minutes went on the stopped-server confusion.

## 2026-12-12 Integration tests

- **Prompt/intent:** Prove the API behaviours that matter: triage order, concurrency, validation, uploads and the async worker.
- **What AI gave me:** A `WebApplicationFactory` fixture and 17 API tests on top of the unit tests.
- **What I accepted / changed / rejected, and WHY:**
  - AI advised against SQLite or an in-memory database for the tests. I accepted because neither supports `rowversion`, so the 409 path could not be tested. The tests use a separate SQL Server database (`ClaimsWorkbench_Tests`), overridable with `CLAIMS_TEST_CONNECTION`.
  - AI added a simultaneous-update test (two requests with the same ETag, exactly one 200 and one 409) alongside the sequential stale-ETag test, because the simultaneous case is what the database-level check exists for.
  - AI wrote each test to create its own claim with a unique number instead of relying on seed data, so tests do not break if the seed changes.
- **Where AI was wrong / caught:** I was told to stop `dotnet run` before `dotnet test` but was not told how to find the running process. The build failed with MSB3021 because `Claims.Api.exe` was locked by process 12888, and I stopped it with `Stop-Process`. After that all 42 tests passed on the first run.
- **Time saved or lost:** About 20 minutes, mostly the locked-file detour. Writing the tests by hand would have taken well over an hour.

## 2026-12-12 Frontend rebuilt in React and JavaScript

- **Prompt/intent:** I only know React and JavaScript, so I asked the AI to rebuild the frontend using those.
- **What AI gave me:** A caseload screen, a claim detail screen, a `useApi` hook in place of TanStack Query, component tests and ADR 0003, delivered as a zip.
- **What I accepted / changed / rejected, and WHY:**
  - Rejected TypeScript and TanStack Query, because I need to explain and debug the code myself.
  - Accepted the trade-off of losing compile-time type checks and a shared data cache.
- **Where AI was wrong / caught:**
  - It chose TypeScript without asking what I know. The first version failed the build with 12 type errors and then showed a blank page.
  - Its install steps deleted `src` before checking that the zip was downloaded, which left the project without source files until I copied them in.
  - Its instructions for extracting and copying were unclear, and I had to ask several times. Copying the folders in File Explorer worked.
- **How I checked it:** `npm run build` passed on my machine. VS Code still showed red markers on the folders, so I did not rely on the editor colours alone.
- **Time saved or lost:** The screens were generated quickly, but I lost time building the TypeScript version, replacing it and getting the files into place.

## 2026-12-12 Dropped the Docker setup

- **What happened:** The AI planned a `docker-compose.yml` to make setup easier for a reviewer. I don't have Docker installed, so I could not test it.
- **Decision:** I removed it rather than ship instructions I had not run. The trade-off is that a reviewer needs a local SQL Server.

## 2026-12-13 Removing documents

- **Prompt/intent:** I found while using the app that an attached document could not be removed.
- **What AI gave me:** A delete endpoint, a Remove button with confirmation, a timeline entry and extra test assertions.
- **Where AI was wrong:** The earlier design covered upload and download only, so a wrongly attached file would have stayed on the claim. I caught this by testing the UI myself.

## 2026-12-13 Missing error state on the dashboard tiles

- **What happened:** I asked whether anything was missing. The AI re-checked and found that its redesign left the tiles loading forever if the summary request failed.
- **Fix:** An error message with Retry, and two caseload page tests.
- **Lesson:** A redesign can silently remove error handling, and the existing tests did not cover it.

## 2026-12-13 UI iterations

- **Prompt/intent:** I wanted a more professional screen and shared a layout picture.
- **What AI gave me:** New styling, a claim panel, a header, footer, icons and action cards.
- **What I changed and why:** The claim panel appeared on the home page by default. I rejected that and had it open only when a claim is clicked. I also asked for more colour and a bigger claim page, and questioned whether Refresh worked, which led to showing the last-updated time again.

## Reflection: AI's effect on pace and quality

**Pace.** AI produced the backend, screens, tests and documents far faster than I could have typed them. A lot of that gain was lost to setup problems, empty files, wrong folders, copying files into place and reworking the UI.

**Quality.** It gave me patterns I would not have used on my own, such as `If-Match` concurrency and a background worker. It also made mistakes: unpinned packages, a TypeScript frontend I could not maintain, install steps that deleted `src` before the new files were there, and a redesign that dropped information from the screen. It had not included a way to remove a document.

**What I learned.** Build and run after every step, use the screen as a user would, and reject anything I cannot explain.

