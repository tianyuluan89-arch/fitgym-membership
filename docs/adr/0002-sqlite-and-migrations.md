# ADR 0002: SQLite through EF Core, schema in migrations

Status: accepted

## Context

The services originally kept their rows in `private readonly List<T>`. Every POST returned
201 and every GET came back empty, because the list died with the request. The project
needed storage that a reviewer could run without installing a database server, and a
schema that could be reproduced on another machine.

## Decision

EF Core 9 with the SQLite provider, one `DbSet` per entity, and the schema created by
migrations (`Migrations/`). `Program.cs` calls `Database.Migrate()` at start-up, so a
fresh clone creates `fitgym.db`, applies every migration and seeds the demo data.

## Consequences

- Clone, `dotnet run`, and the API has two plans, two trainers, five classes and four
  demo accounts.
- A schema change is a migration file in the repository, reviewable in the diff, and it
  is applied by the same command on every machine.
- SQLite has one writer at a time. That is acceptable for a course project and for the
  demo; a production deployment would move to PostgreSQL and only the provider line plus
  the migration types change.

## Rejected alternatives

- **`EnsureCreated()` without migrations.** It creates the schema once and then never
  again: the first column added to an existing database is silently missing. It was the
  state before ADR 0002 and it broke as soon as `UserAccount` was added.
- **In-memory lists.** What the project started with; state disappeared between requests.
- **A server database.** Nothing to install for the reviewer, and the SQL dialect is the
  same one the tests use (ADR 0008).