# Review against the course requirements

This page checks the repository against the five parts of the assignment and points at
the evidence for each one. It is written to be read together with the plan in Redmine
(LUAN2), not instead of it.

## 1. Plan: decomposition and task descriptions (10 points)

| Requirement | Where it is met |
| --- | --- |
| decomposition deep enough, no task larger than a working day | 33 tasks, every leaf between 1 and 5 story points, the largest 5 points |
| task name, description, estimate, start and finish, wiki reference | each leaf has a description with Purpose / Acceptance criteria / Boundary / References, a MoSCoW value, a story point estimate and a time entry |
| tasks of 2-4 hours rather than weeks | the engineering leaves are 3-5 points and carry the actual time spent (20-65 minutes each) |

## 2. Task tracking: leading the project to the end (10 points)

| Requirement | Where it is met |
| --- | --- |
| the board reflects the real state | every completed item sits in Done with a comment naming the commit, the merge and the test result |
| changes to the plan are recorded | the time entries record the real duration next to the estimate; a task that ran longer than planned says why in its comment |
| the work continues to the deadline | the remaining items (demo video, submission) are on the board in To do, not only in a chat |

## 3. Documentation: technical wiki (10 points)

| Requirement | Where it is met |
| --- | --- |
| technical, useful for support | `docs/architecture.md`, `docs/adr/0001-0008` |
| an outside developer can get involved | README (run it, log in, call an endpoint), `docs/architecture.md` (where each rule lives), ADRs (why) |
| describes the system as built, not as intended | every document names real files, real classes and real commit-level behaviour |

## 4. Git: commit design (10 points)

| Requirement | Where it is met |
| --- | --- |
| short title, then a detailed body | every commit: a title line, a blank line, then what changed and why |
| the commit says what, not only that something happened | e.g. `Complete the API surface: ...` lists the four endpoints and the reason a delete became a cancel |
| branches and review | a feature branch per change, pull requests #2 to #5 reviewed and squashed into `develop`, then `develop` merged into `main` |
| CI on every push | GitHub Actions: restore, build, test, coverage, then a container build that runs the image and asks for `/health`; every run green |

## 5. Project: the implemented system (10 points)

| Requirement | Where it is met |
| --- | --- |
| it works end to end | 22 endpoints, JWT login, subscription, payment, booking, attendance, statistics; verified against a real SQLite file |
| state survives a restart | EF Core migrations, `Database.Migrate()` at start-up, `.db` ignored in git |
| rules are enforced, not assumed | 17 rules in the README, each with the status code and the file that returns it |
| it is tested | 72 tests, 93.1% line and 74.8% branch coverage |
| errors are usable | every failure is problem+json with a `traceId` and, where it matters, a `code` |
| it can be operated | one line per request in the log, `/health`, `/api/stats`, Swagger UI with bearer auth |
| another machine can run it | `Dockerfile`, `global.json`, one `docker run` in the README, image built by CI |

## What is still missing

| Gap | Why it matters | Status |
| --- | --- | --- |
| a three minute demo video | the fastest way for a reviewer to see the system working | on the board, not recorded yet; the instructor said the backend code is enough and a task link is what he needs |
| start and finish dates on the plan | the assignment asks for both, the board carries the estimate and the time spent | the engineering tasks carry a start and a deadline on the board; the parent tasks carry the estimate only |
| the final submission | the repository closes after the deadline | on the board, waiting for the video |

## How to verify the claims above in ten minutes

1. `dotnet run`, open `/swagger`, log in as `demo@fitgym.local` / `Demo1234!`.
2. Subscribe, pay, book a class, cancel the booking, read `GET /api/members/1/history`.
3. Log in as `admin@fitgym.local` / `Admin1234!`, cancel a class, then `GET /api/workout-classes`
   (four rows) and `GET /api/workout-classes?status=All` (five, one cancelled).
4. `GET /api/subscriptions?status=Active` and `GET /api/payments` as the admin, then the same
   two calls as the demo member: only the member's own rows come back.
5. `dotnet test FitGym.sln` - 72 passed.
6. `docker build -t fitgym .` and `docker run -p 8080:8080 fitgym`, then `/health`.
7. Open the Actions tab - every run green, including the container job.