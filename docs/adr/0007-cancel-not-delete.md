# ADR 0007: A class is cancelled, never deleted; the seat counter is kept in a transaction

Status: accepted

## Context

Two problems met here.

First, the seat counter. `EnrolledCount` is stored on the class, next to `Capacity`.
Checking "is it full" and then incrementing were two separate statements, so two members
could both read the last free seat and both take it.

Second, deletion. `DELETE /api/workout-classes/{id}` has to do something with the bookings
and attendance that point at the class. The foreign keys are `Restrict` on purpose: a real
delete either fails or has to delete the history with it.

## Decision

- `BookingService.BookClass` opens a transaction, checks the class (exists, not cancelled,
  not full, no clash for the member), inserts the booking and increments the counter
  inside that transaction, then commits. The same transaction makes the two statements
  atomic.
- `DELETE /api/workout-classes/{id}` does not delete. It sets `Status = Cancelled`,
  cancels the bookings that were still `Booked`, and resets `EnrolledCount` to zero.
- A cancelled class is rejected by `BookClass` (`409 CLASS_CANCELLED`), by `Update`
  (`409`), and the second cancel is `409 CLASS_ALREADY_CANCELLED`.
- The class list hides cancelled rows unless `status=Cancelled` or `status=All` is asked
  for, because a cancelled class is not something a member can book any more.

## Consequences

- Attendance and cancelled bookings keep pointing at a row that exists, so the member's
  history stays readable after the club calls a class off.
- `EnrolledCount` can still drift if a row is edited by hand; the list endpoint and the
  history read the stored counter, not a `COUNT(*)`. The counter is corrected on
  cancellation and decremented on a cancelled booking, which covers every path the API
  exposes.
- The rule is visible in the API: a cancelled class still appears with `status=All`, which
  is what a receptionist needs when a member asks why their class disappeared.

## Rejected alternatives

- **`OnDelete(Cascade)` for bookings and attendance.** One line, and the history of every
  member who ever attended disappears with the class.
- **A separate `ClassCancellation` table.** More correct for an audit trail, but the
  `Status` column carries the same information at this scale.