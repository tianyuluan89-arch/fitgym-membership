# Technical documentation

This folder is written for the person who has to pick the project up, not for the
person who wrote it. It answers three questions: what the system is made of, what the
data looks like, and why each decision was taken.

| Document | What it gives you |
| --- | --- |
| [architecture.md](architecture.md) | layers, request pipeline, entity diagram, where each rule lives |
| [adr/](adr/) | one page per decision, with the alternative that was rejected |
| [review.md](review.md) | the repository checked against the five parts of the assignment, with the evidence for each |
| [../README.md](../README.md) | how to run it, the endpoint table and the business rules |

## Reading order for a new developer

1. `README.md` - start the API, log in, call one endpoint.
2. `architecture.md` - see where the code for that endpoint lives.
3. The ADR that matches the part you are about to change.
4. `FitGym.Tests` - the suite is the executable version of the business rules.

## Decisions at a glance

| ADR | Decision | Why it matters today |
| --- | --- | --- |
| 0001 | services behind interfaces, thin controllers | rules are testable without HTTP |
| 0002 | SQLite through EF Core, schema in migrations | the demo survives a restart |
| 0003 | JWT bearer, roles from the account row | a member cannot act as staff |
| 0004 | every error as problem+json | one shape for the client to parse |
| 0005 | list endpoints return a page | the API does not grow with the data |
| 0006 | structured logging, optional ILogger | state changes are traceable by id |
| 0007 | a class is cancelled, never deleted | booking and attendance history survives |
| 0008 | in-memory SQLite in tests | the suite tests real SQL, not a mock |