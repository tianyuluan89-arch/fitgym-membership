# ADR 0005: List endpoints return a page, not the table

Status: accepted

## Context

`GET /api/members` and `GET /api/workout-classes` returned every row. With the five seeded
classes that is invisible; with a real gym it is a response that grows without a limit and
a query that a client cannot resume.

## Decision

A shared `PagedResult<T>`: `Items`, `Page`, `PageSize`, `TotalCount`, `TotalPages`,
`HasNext`, `HasPrevious`. Both endpoints take `page` (from 1) and `pageSize` (default 20,
maximum 100) with `[Range]`, so an out-of-range value is a 400 problem+json rather than a
silently clamped result. The query counts first, then `Skip`/`Take`, and orders by a
stable key (`Id`, or `Schedule` then `Id`) so two consecutive pages never overlap.

## Consequences

- `totalCount` is correct even when `page` is past the end (the page is empty, the total
  is not zero); `PaginationTests` checks exactly that.
- The contract is one shape for every list, including the new `GET /api/bookings`.

## Rejected alternatives

- **Cursor pagination.** Better for a feed that changes while it is being read, but the
  clients here are a reception desk and a demo, and a page number is easier to explain.
- **Changing the existing endpoints to return a bare array with headers.** Would break the
  clients written against the array and leave the metadata out of the JSON.