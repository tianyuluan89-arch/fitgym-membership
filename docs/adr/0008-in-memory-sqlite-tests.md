# ADR 0008: In-memory SQLite in tests, not mocks

Status: accepted

## Context

The service tests need a database. Mocking `DbContext` and `DbSet` is the usual shortcut,
but it hides the parts that actually break: a foreign key, a transaction, `SaveChanges`
being forgotten, a query that only fails in SQL.

## Decision

- `TestDb.Create()` opens a `DataSource=:memory:` SQLite connection, keeps it open for the
  lifetime of the fixture, and calls `EnsureCreated()`. The connection has to stay open:
  the in-memory database disappears when the last connection closes.
- `IntegrationFixture` replaces the file database with the same in-memory database through
  `services.RemoveAll<DbContextOptions<FitGymDbContext>>()` and a fresh `AddDbContext`,
  then serves it to `WebApplicationFactory`.
- Each test class gets its own fixture instance, so two classes do not see each other's
  rows; inside a class, tests seed the rows they need with fixed ids (`SeedClass`,
  `SeedBooking`, `SeedActiveSubscription`).

## Consequences

- The suite runs in about a second and tests real SQL, real foreign keys and real
  transactions.
- A test that seeds a row can collide with another test in the same class; the fixed ids
  (`Id = 40..44` in `ApiSurfaceTests`) are chosen to avoid that, and the seeds are
  first-or-create rather than blind inserts.
- `Data Source=:memory:` is a different connection string from the file database, so a
  test can never touch `fitgym.db`.

## Rejected alternatives

- **Moq over the DbContext.** Would pass while `SaveChanges` is missing from the service.
- **A file database per test run.** Slower, and leaves files behind when a test crashes.
- **`EnsureDeleted`/`EnsureCreated` around every test.** Works, but recreates the schema
  for each test and makes the class-level fixture pointless.