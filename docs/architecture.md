# Architecture

## Layers

```
HTTP request
    |
    v
Controllers            Controllers/*.cs
    |                  validate input, take the caller id from the token claim,
    |                  turn a service result into a status code or a problem+json body
    v
Services               Services/*.cs
    |                  the business rules, one interface per service, registered with DI
    |                  log the state changes
    v
Data                   Data/FitGymDbContext.cs, Models/*.cs
    |                  EF Core 9, SQLite, one DbSet per entity, Restrict on the
    |                  foreign keys that carry history
    v
fitgym.db
```

Nothing above the data layer knows about SQL; nothing below the controllers knows about
HTTP. The controllers are thin on purpose: `BookingsController.Book` decides the status
code, `BookingService.BookClass` decides whether the booking is allowed at all.

## Request pipeline

`Program.cs`, in order:

1. `RequestLoggingMiddleware` - one line per request, before anything can reject it, so a
   401 is logged too.
2. `UseExceptionHandler` + `GlobalExceptionHandler` - an unhandled exception becomes a
   500 problem+json with a traceId.
3. `UseStatusCodePages` - a bare 404 for an unknown route also comes back as problem+json.
4. `UseAuthentication` / `UseAuthorization` - JWT bearer, roles from the token.
5. `MapControllers`.
6. `Database.Migrate()` at start-up, so a fresh clone has a schema and the seed data.

## Entities

```mermaid
erDiagram
    MEMBER ||--o{ SUBSCRIPTION : holds
    MEMBER ||--o{ BOOKING : makes
    MEMBER ||--o{ ATTENDANCE : attends
    MEMBER ||--o| USER_ACCOUNT : logs_in_with
    MEMBERSHIP_PLAN ||--o{ SUBSCRIPTION : sold_as
    SUBSCRIPTION ||--o{ PAYMENT : paid_by
    TRAINER ||--o{ WORKOUT_CLASS : teaches
    WORKOUT_CLASS ||--o{ BOOKING : booked_in
    WORKOUT_CLASS ||--o{ ATTENDANCE : checked_in_to

    MEMBER {
        int Id PK
        string FullName
        string Email UK
        string Phone
        date DateOfBirth
        datetime RegisteredAt
        string Status
    }
    USER_ACCOUNT {
        int Id PK
        string Email UK
        string PasswordHash
        string Role
        int MemberId FK
    }
    MEMBERSHIP_PLAN {
        int Id PK
        string Name
        int DurationMonths
        decimal Price
        int MaxMonthlyBookings
    }
    SUBSCRIPTION {
        int Id PK
        int MemberId FK
        int PlanId FK
        datetime StartDate
        datetime EndDate
        string Status
    }
    PAYMENT {
        int Id PK
        int SubscriptionId FK
        decimal Amount
        datetime PaidAt
        string Method
        string Status
    }
    TRAINER {
        int Id PK
        string FullName
        string Email
        string Specialty
        string Status
    }
    WORKOUT_CLASS {
        int Id PK
        int TrainerId FK
        string Name
        datetime Schedule
        int Capacity
        int EnrolledCount
        string Status
    }
    BOOKING {
        int Id PK
        int MemberId FK
        int ClassId FK
        datetime BookedAt
        string Status
    }
    ATTENDANCE {
        int Id PK
        int MemberId FK
        int ClassId FK
        datetime CheckedInAt
        string Status
    }
```

`EnrolledCount` is a counter kept next to `Capacity` instead of a `COUNT(*)` on every
check: it is incremented inside the same transaction as the booking, so two members
cannot take the last seat (see ADR 0007 and `BookingService.BookClass`).

`WorkoutClass.Status` is `Scheduled` or `Cancelled`. A cancelled class keeps its row so
the bookings and attendance that point at it still resolve (ADR 0007).

## Where each rule lives

| Rule | Code |
| --- | --- |
| a class is full, a member has a clash | `BookingService.BookClass` |
| cancelling frees the seat | `BookingService.CancelBooking` |
| a subscription turns Active only after payment | `PaymentService.RecordPayment` |
| an expired subscription is closed on read | `SubscriptionService.GetActiveSubscription` |
| a member can only act on their own rows | controllers, member id from the token |
| a member can only read their own subscriptions and payments | `SubscriptionsController`, `PaymentsController`, 403 otherwise |
| a cancelled class cannot be booked | `BookingService.BookClass`, `CLASS_CANCELLED` |
| capacity cannot drop below the seats taken | `WorkoutClassesController.Update` |
| every error is problem+json | `Program.cs`, `GlobalExceptionHandler` |

## Tests

`FitGym.Tests` is split by the thing it protects:

| File | What it pins down |
| --- | --- |
| `BookingServiceTests` | capacity, clash, cancellation counter |
| `MemberServiceTests`, `PaymentServiceTests` | registration, payment rules |
| `BusinessRuleTests` | the rules as HTTP calls |
| `OwnershipTests` | a member cannot touch somebody else's rows |
| `AuthTests` | password hashing, login, unknown email and wrong password |
| `ProblemDetailsTests`, `ExceptionHandlerTests` | the error shape |
| `PaginationTests` | page metadata, limits |
| `LoggingTests` | the request line and the business events |
| `ApiSurfaceTests` | bookings list, class update and cancel, member history |
| `ReadEndpointsTests` | subscription and payment lists, their filters and their 403s |

`TestDb` gives a service test its own in-memory SQLite database;
`IntegrationFixture` does the same for `WebApplicationFactory`, so an HTTP test and a
unit test see the same SQL dialect (ADR 0008).