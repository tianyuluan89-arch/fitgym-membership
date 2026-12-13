# ADR 0001: Business rules in services behind interfaces

Status: accepted

## Context

The first version put the rules inside the controllers. Every controller then needed a
database, so a rule could only be tested by starting the whole application, and the same
check (does this member have an active subscription) was copied into two controllers.

## Decision

Each area has a service with an interface: `IMemberService`, `IBookingService`,
`ISubscriptionService`, `IPaymentService`, `IAttendanceService`, `IAuthService`. The
controller validates the shape of the request, takes the caller identity from the token
and maps the result to a status code. The service owns the rule, the transaction and the
log line.

## Consequences

- A rule can be tested with a database and no HTTP: see `BookingServiceTests`.
- The HTTP mapping is explicit: `"CLASS_FULL"` becomes a 409 in one place, in the
  controller, not in the service.
- A new caller (a background job, a CLI) can use the same rule without going through HTTP.

## Rejected alternatives

- **Rules in the controller.** Fastest to write, but untestable without a request and
  duplicated as soon as a second entry point appears.
- **A generic repository over the DbContext.** Adds a layer without a rule to put in it;
  the services already use EF Core directly and the queries are short.