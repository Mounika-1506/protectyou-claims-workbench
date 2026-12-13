# ADR 0003: Frontend in React with JavaScript and a custom data hook

- **Status:** Accepted. Replaces the TypeScript and TanStack Query choice in ADR 0001.

## Context

The brief lets me choose the frontend and asks me to justify it against the adjuster's use case. An adjuster works in one long-lived, interactive session: scan a list, open a claim, act, return. There is no public traffic, search-engine need or content to render on a server.

The AI's first plan used React, TypeScript, Vite and TanStack Query. I know React and JavaScript, not TypeScript, and I must be able to explain and debug every line in a walkthrough. That first version also failed to build (12 type errors) and showed a blank page.

## Decision

- **React with JavaScript**, built with **Vite**.
- **React Router** for two routes: the caseload and `/claims/:id`, so each claim has its own link.
- A small **`useApi` hook** loads server data. It handles loading and error state, request cancellation, a 15-second timeout, one retry for failed reads, refresh, and reload when the window regains focus.
- **State:** server data lives in `useApi`, filters live in the URL (so a view can be bookmarked and survives refresh), and form input stays in the component. There is no global store.
- **Tests:** Vitest and Testing Library, for the status conflict and rollback, caseload error and empty states, and SLA labels.
- **Styling:** plain CSS with no UI or animation library, and animations that respect reduced-motion settings.

## Alternatives considered

| Option | Why not chosen |
|---|---|
| React with TypeScript | Safer at compile time, and the right call for a team that knows it. Rejected here because I cannot defend code I don't understand. |
| TanStack Query | Gives caching, deduplication and background refetch. Two screens need little of that. `useApi` is about a page long and I can explain it fully. |
| Redux or another global store | The only shared state is the URL and server data, so a store adds ceremony. |
| Next.js | Server rendering and routing are not needed for an internal tool behind a login. |
| Angular or Vue | Capable, but I would be learning the framework during the assessment. |

## Consequences

**Good**

- I can explain every part of the code.
- Few dependencies and fast builds.
- The claim page shows a status change at once and rolls back with a message if the server refuses it (409 or 422).

**Trade-offs**

- No compile-time type checks. The API contract is kept in line by hand and by the backend integration tests. A next step is TypeScript or types generated from the API's OpenAPI document.
- No shared cache. The caseload and the claim page can each load the same data, and a change on one screen shows on the other only after a reload. For this size that costs little.
- No lint setup. It was configured for TypeScript and removed.
- Frontend tests are few. They cover the riskiest paths, not every screen state, and there are no browser end-to-end tests.

**Operational realities**

- *Latency:* placeholders while loading, a timeout, and no blocked screen.
- *Errors:* a failed refresh keeps the last data on screen and shows an error with Retry. The dashboard tiles show their own error and do not hide the claim table.
- *Data freshness:* reload on window focus, a Refresh button with a last-updated time, polling while a repairer message is Pending, and the 409 warning when another adjuster has changed a claim.

## When to revisit

Move to TypeScript and TanStack Query if the app grows beyond a few screens, several people maintain it, or the same data is shown in many places.
