# ADR 0006: Structured logging, with an optional logger in the services

Status: accepted

## Context

The API had no logging of its own. When a request failed during a demo there was nothing
to look at except the framework's own lines, and nothing said which member registered or
which payment activated a subscription.

## Decision

- `RequestLoggingMiddleware` runs first in the pipeline and writes one line per request:
  method, path, status, elapsed milliseconds, user id, role and trace id. A request of
  500 ms or more is repeated at `Warning`. Running first means a 401 and a 403 are logged
  as well.
- The five business services log their state changes with the ids needed to follow them
  up: member registered, subscription created, payment recorded, booking created,
  booking cancelled (with the class whose seat came back), member checked in.
- The logger is an optional constructor parameter with a `NullLogger<T>` fallback:
  `public BookingService(FitGymDbContext db, ILogger<BookingService>? logger = null)`.
  The DI container always supplies the real one; the 14 places in the tests that build a
  service with `new BookingService(db)` keep compiling.
- `appsettings.json` sets `Microsoft.EntityFrameworkCore.Database.Command` to `Warning`,
  so the SQL statements do not bury the application's own lines.

## Consequences

- One id, the `traceId`, appears both in the response of a failed call and in the request
  line, so a user report can be traced to a log entry.
- `LoggingTests` captures the messages with a `RecordingLogger<T>` and asserts on the
  template arguments rather than on a formatted string.

## Rejected alternatives

- **Serilog with a file sink.** A package and a configuration file for what the built-in
  console provider already does at this scale.
- **Logging inside the controllers.** The controller knows the status code but not why the
  rule failed; the service knows both.