# ADR 0004: Every error is problem+json

Status: accepted

## Context

The endpoints answered a failure in three different shapes: `NotFound()` with no body,
`BadRequest(new { error = "..." })`, and for an unhandled exception the default developer
page. A client had to guess which one it got, and a reviewer could not tell an expected
conflict from a crash.

## Decision

ASP.NET Core's built-in `ProblemDetails`, configured once in `Program.cs`:

- `AddProblemDetails` with `CustomizeProblemDetails` filling `instance` (the path) and a
  `traceId`, so a report from a user can be matched to a log line.
- `GlobalExceptionHandler` turns an unhandled exception into a 500 problem with the
  message only in Development, and logs the method and path.
- `UseStatusCodePages` does the same for a bare 404 on an unknown route.
- Controllers return `Problem(...)` instead of `NotFound()` / `new { error }`, and a
  business conflict carries a machine-readable `code`: `CLASS_FULL`, `SCHEDULE_CONFLICT`,
  `ACTIVE_SUBSCRIPTION_REQUIRED`, `CLASS_CANCELLED`, `CAPACITY_BELOW_ENROLLED` and so on.

## Consequences

- One shape for every failure: `type`, `title`, `status`, `detail`, `instance`, `traceId`,
  plus `code` where the caller is expected to branch on the reason.
- The old `error` field is kept as an extension, so nothing that read it breaks.
- `ProblemDetailsTests` and `ExceptionHandlerTests` pin the shape down, including that a
  401 and a 403 are problem+json too.

## Rejected alternatives

- **A custom error envelope.** Would work, but would be one more thing a client has to
  learn; problem+json is the standard and Swagger already documents it.
- **Returning exception messages in production.** Leaks table and column names, and turns
  a bug into an information disclosure.