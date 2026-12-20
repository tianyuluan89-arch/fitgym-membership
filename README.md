# FitGym Membership API

[![build-and-test](https://github.com/tianyuluan89-arch/fitgym-membership/actions/workflows/ci.yml/badge.svg)](https://github.com/tianyuluan89-arch/fitgym-membership/actions/workflows/ci.yml)

A REST API for a gym: members and their subscriptions, payments, scheduled workout
classes, bookings and attendance. Built as the SE (Introduction to Software Engineering)
project for group 972405.

## Stack

| Layer | Technology |
| --- | --- |
| Web | ASP.NET Core 9 Web API, Swagger UI |
| Business rules | Services behind interfaces, registered with DI |
| Persistence | Entity Framework Core 9 on SQLite |
| Security | JWT bearer tokens with role-based authorization |
| Tests | xUnit: 72 tests (service rules and API integration), 93% line / 75% branch coverage, run by GitHub Actions on every push |

## Project layout

```
Controllers/        HTTP endpoints, request validation and status codes
Services/           business rules (booking, subscription, payment, attendance, tokens)
Models/             the eight entities
Data/               FitGymDbContext and the demo seed
FitGym.Tests/       unit tests and API integration tests
docs/               architecture, entity diagram and the decision records
postman/            Postman collection for manual checks
```

## Documentation

`docs/architecture.md` shows the layers, the request pipeline, the entity diagram
(mermaid) and where each business rule lives. `docs/adr/` holds eight decision records:
the layering, SQLite with migrations, JWT and password hashing, problem+json, pagination,
structured logging, cancelling a class instead of deleting it, and the in-memory SQLite
test setup. Each one states the alternative that was rejected and why.

## Getting started

Requires the .NET 9 SDK.

```
git clone https://github.com/tianyuluan89-arch/fitgym-membership.git
cd fitgym-membership
dotnet restore
dotnet run
```

The API listens on the port printed in the console. The Swagger UI is served at
`/swagger` in every environment, and the host root redirects there, so the API can be
explored right after `dotnet run`. The raw description is at `/swagger/v1/swagger.json`
(OpenAPI 3.0), with the JWT **Authorize** button already configured.

`global.json` pins the SDK to the 9.0 line, so a machine with a newer SDK still builds
the project with the version the course uses.

## Run in a container

The Dockerfile builds twice: an SDK stage publishes the app, an ASP.NET runtime stage
serves it. The image listens on 8080 and keeps the SQLite file on a volume, so the demo
data is still there after a restart.

```
docker build -t fitgym .
docker run -p 8080:8080 -v fitgym-data:/app/data fitgym
```

`curl http://localhost:8080/health` answers once the migrations have run. The connection
string can be overridden with `-e ConnectionStrings__FitGym="Data Source=/app/data/fitgym.db"`
if the database should live somewhere else. CI builds the image and asks for `/health`
on every push, so a broken Dockerfile fails the build instead of the handover.

## Database

The API stores everything in a SQLite file, so data survives a restart.

- The file is `fitgym.db` in the project directory and is excluded from git.
- The schema is created and versioned by EF Core migrations, not by `EnsureCreated`:
  the app calls `Database.Migrate()` on startup, which applies only the migrations the
  database has not seen yet and records them in `__EFMigrationsHistory`.
- `Migrations/` holds the migrations themselves; `InitialCreate` is the baseline that
  matches the current model. After changing an entity, add another one with
  `dotnet ef migrations add <Name> --output-dir Migrations` and the next start applies it.
- The first run also loads the demo data: two trainers, two membership plans, five
  workout classes, one demo member and the four demo accounts.
- To start from an empty database, stop the API, delete `fitgym.db` and run it again.
- The connection string is `ConnectionStrings:FitGym` in `appsettings.json`.

## Authentication

`POST /api/auth/register` takes a name, an email and a password, creates the member and
returns a token for it.
`POST /api/auth/login` with `{"email": "demo@fitgym.local", "password": "Demo1234!"}`
returns a token and the role behind that account. Send the token as
`Authorization: Bearer <token>`.

Passwords are never stored as text: the account table keeps a PBKDF2-SHA256 hash
(100 000 iterations, 16-byte random salt) and the comparison is constant-time, so two
registrations with the same password get different hashes. The role comes from the stored
account, not from the request, and a wrong password and an unknown email get the same
`401` answer so the endpoint does not reveal which addresses exist.

Seeded accounts (development only):

| Email | Password | Role |
| --- | --- | --- |
| demo@fitgym.local | Demo1234! | Member (member 1) |
| reception@fitgym.local | Reception1234! | Receptionist |
| trainer@fitgym.local | Trainer1234! | Trainer |
| admin@fitgym.local | Admin1234! | Admin |

Available roles are `Member`, `Trainer`, `Receptionist` and `Admin`. An unknown role is
rejected with `400`.

## Endpoints

| Method | Route | Role | Purpose |
| --- | --- | --- | --- |
| GET | /health | anonymous | liveness probe, reports whether SQLite answers |
| GET | /swagger | anonymous | interactive API description |
| POST | /api/auth/register | anonymous | register a member, return a token |
| POST | /api/auth/login | anonymous | check the password hash and issue a token |
| GET | /api/stats | Admin, Receptionist | counters computed by the database |
| GET | /api/members | Admin, Receptionist | one page of members (page, pageSize) |
| GET | /api/members/{id} | Admin, Receptionist | read one member |
| GET | /api/members/{id}/history | Member (own), Admin, Receptionist | subscriptions, bookings, attendance and totals of one member |
| GET | /api/membership-plans | anonymous | list membership plans |
| GET | /api/workout-classes | anonymous | one page of classes (page, pageSize, status) |
| POST | /api/workout-classes | Trainer, Admin | schedule a class |
| PUT | /api/workout-classes/{id} | Trainer, Admin | change the trainer, name, time or capacity |
| DELETE | /api/workout-classes/{id} | Admin | cancel a class and the seats it holds |
| GET | /api/bookings | Member (own), Trainer, Receptionist, Admin | one page of bookings (memberId, classId, status) |
| POST | /api/subscriptions | Member (own), Receptionist, Admin | create a pending subscription |
| GET | /api/subscriptions | Member (own), Receptionist, Admin | one page of subscriptions (memberId, status) |
| GET | /api/subscriptions/active/{memberId} | Member (own), Receptionist | active subscription of a member |
| GET | /api/payments | Member (own), Receptionist, Admin | one page of payments (subscriptionId, memberId) |
| POST | /api/payments | Member (own), Receptionist, Admin | record a payment and activate the subscription |
| POST | /api/workout-classes/{classId}/book | Member | book a class |
| DELETE | /api/bookings/{id}/cancel | Member (own), Receptionist, Trainer, Admin | cancel a booking |
| POST | /api/attendance | Trainer, Admin | check a member in to a class |

## Logging

Two layers, both structured (`ILogger` templates with named arguments, so the values are
searchable fields rather than a concatenated string):

- `Infrastructure/RequestLoggingMiddleware.cs` writes one line per request, including the
  ones that end in 401/403, because it is registered first in the pipeline:

  ```
  HTTP POST /api/payments responded 201 in 24 ms (user 1, role Member, trace 0HNQOTC1KPH7A:00000001)
  ```

  A request that takes 500 ms or more is logged again at `Warning` ("Slow request ...").
- The business services log the events that change state, with the ids needed to follow
  them up: member registered, subscription created, payment recorded, booking created,
  booking cancelled (with the class whose seat came back) and member checked in.

```
Subscription 1 created for member 1 on plan 1; it becomes Active after a payment
Payment 1 of 30 card recorded for subscription 1; the subscription is now Active
Booking 1 created: member 1 took a seat in class 1
```

Levels live in `appsettings.json`: `Information` for the application, `Warning` for
ASP.NET Core and for EF Core SQL commands, which keeps the log readable during a demo.
The `traceId` in the request line is the same value a client sees in the `problem+json`
body of a failed call, so one id connects the report to the log entry.
## Tests and coverage

```bash
dotnet test FitGym.sln
dotnet test FitGym.sln --collect:"XPlat Code Coverage" --results-directory TestResults
```

The suite covers the service rules (capacity, double booking, subscription lifecycle,
payments, attendance, ownership, pagination, logging) and the HTTP layer through
`WebApplicationFactory` (authentication, problem+json bodies, paging parameters).
Latest run: 64 passed, 0 failed, 93.1% of lines and 74.8% of branches in `FitGym`.
CI repeats the run on every push to `main` or `develop`, writes the two numbers to the
job summary and keeps `coverage.cobertura.xml` as a build artifact.

## Pagination

The two list endpoints return a page, not the whole table:
`GET /api/members?page=1&pageSize=20` and `GET /api/workout-classes?page=1&pageSize=20`.

```json
{
  "items": [ ... ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 5,
  "totalPages": 1,
  "hasNext": false,
  "hasPrevious": false
}
```

- `page` starts at 1, `pageSize` is capped at 100; anything outside the range is rejected
  with `400` problem+json by the `[Range]` attributes, so one call cannot pull the table.
- The total is counted before the page is taken, so `totalCount` stays correct when the
  requested page is past the end (an empty `items` with `hasNext: false`).
- Rows are ordered by a stable key (`Member.Id`, `WorkoutClass.Schedule` then `Id`) so
  page 1 and page 2 never share a row.
## Errors

Every failure leaves the API in the same shape: HTTP `application/problem+json`
(RFC 9457) with `type`, `title`, `status`, `detail`, `instance` and a `traceId` that
matches the log entry.

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.2",
  "title": "Unauthorized",
  "status": 401,
  "detail": "Invalid email or password.",
  "instance": "/api/auth/login",
  "traceId": "0HNQO24ACGUU6:00000001",
  "error": "Invalid email or password."
}
```

- Controllers return `Problem(...)`, automatic model validation returns
  `ValidationProblemDetails` with an `errors` object, and a status-only result
  (`404` for an unknown URL, `403` from the JWT handler) gets the same body through
  `UseStatusCodePages()`.
- An exception nobody caught is turned into a `500` problem by
  `Infrastructure/GlobalExceptionHandler.cs` and logged with the request method and
  path; the exception message is only echoed in Development.
- `traceId` is the link between a client report and the log line, and `error` repeats
  `detail` so clients written against the earlier `{"error": "..."}` shape keep working.

## Business rules

1. A booking is rejected with `409` when the class is full.
2. A booking is rejected with `409` when the member already holds an active booking in
   the same time slot.
3. A booking is rejected with `403` when the member has no active, unexpired subscription.
4. A subscription becomes `Active` only after a payment is recorded.
5. A member cannot check in twice to the same class (`409`).
6. Email addresses are unique (`409` on a second registration with the same address).
7. Cancelling a booking returns the seat to the class, so the counter never drifts.
8. A subscription or a class that does not exist is reported with `404` instead of a
   database error.
9. A payment of zero or less is rejected with `400`.
10. A subscription whose end date has passed is closed as `Expired` the next time it is
    read, because nothing runs in the background.
11. A member can only cancel their own booking, subscribe themselves and pay for their
    own subscription (`403` otherwise); staff can act on behalf of any member. The
    member id always comes from the token claim, never from the request body.
12. A login is only accepted when the password matches the stored PBKDF2 hash; the role
    comes from the account row, so naming a role in the request body changes nothing.
13. Every error, including an unhandled exception, is returned as problem+json with a
    traceId; see the Errors section.
14. A class is never deleted for real: `DELETE` marks it `Cancelled`, cancels the bookings
    that were still `Booked` and resets the counter. The attendance history and the
    cancelled bookings keep pointing at a row that exists.
15. A cancelled class cannot be booked (`409 CLASS_CANCELLED`) or changed (`409`), and
    cancelling it twice is `409 CLASS_ALREADY_CANCELLED`.
16. The capacity of a class cannot drop below the number of seats already taken
    (`409 CAPACITY_BELOW_ENROLLED`).
17. The list of classes hides cancelled rows unless `status=Cancelled` or `status=All` is
    requested, and a member's booking list always belongs to that member: asking for
    another member's `memberId` is `403`.

## Tests

```
dotnet test
```

The suite covers the service rules directly and exercises the API end to end on an
in-memory SQLite database, so it never touches `fitgym.db`.

## Demo walkthrough

1. `dotnet run`, open `/swagger` (the root URL redirects there).
2. `POST /api/auth/login` as `demo@fitgym.local` / `Demo1234!`, copy the token, click Authorize.
3. `GET /api/membership-plans` - two plans come from the database.
4. `POST /api/subscriptions` for the new member, then `POST /api/payments` - the
   subscription turns `Active`.
5. `GET /api/workout-classes`, then `POST /api/workout-classes/{id}/book`.
6. Log in again as `admin@fitgym.local`, call `GET /api/stats` - the
   counters move after every step above; the same call with a `Member` token returns `403`.
7. `GET /health` - the API reports that the database is reachable.
8. Stop the API, start it again, call `GET /api/workout-classes` - the booking is still
   there, because it was written to `fitgym.db`.

## Branching

`main` holds released states, `develop` integrates the work and every task gets a
`feature/LUAN2-xx` branch that is merged back with a merge commit, so the history shows
where each feature started and where it joined.






