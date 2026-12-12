# ADR 0003: React with JavaScript and a small data hook

Status: Accepted. Replaces the TypeScript and TanStack Query choice in ADR 0001.

## Decision
React, JavaScript, Vite and React Router. Server data is loaded by one custom hook, `useApi`.

## Why
I know React and JavaScript well. I need to explain, debug and change every line of the frontend, and two screens do not justify tools I cannot defend.

## Trade-offs
- No compile-time type checks, so API shape mistakes show up at run time. Component tests cover the riskiest path (status change and 409).
- No shared cache or request de-duplication. `useApi` covers cancellation, refresh on focus and keeping old data on error.
- Revisit TypeScript and TanStack Query if screens or developers increase.
