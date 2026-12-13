# ADR 0003: JWT bearer tokens, roles from the account row, PBKDF2 hashes

Status: accepted

## Context

The first authentication step took an email only and issued a token with the role hard
coded to `Member`. Anyone who knew an email address could log in, and nobody could ever
be a trainer. Passwords were not stored at all.

## Decision

- `UserAccount` holds `Email`, `PasswordHash`, `Role` and an optional `MemberId`.
- `PasswordHasher` derives a hash with PBKDF2-SHA256, 100 000 iterations, a 16-byte random
  salt per password, and compares with `CryptographicOperations.FixedTimeEquals`. The
  stored format is `iterations.salt.hash`, so the parameters can be changed later without
  a flag day.
- `AuthService.Login` returns `(token, role)` or `null`. An unknown email and a wrong
  password both return `null`, and the controller answers 401 either way, so the endpoint
  does not reveal which addresses exist.
- The role in the token comes from the account row, never from the request body.

## Consequences

- A member cannot promote themselves by sending `"role": "Admin"`.
- Ownership checks compare the `NameIdentifier` claim with the row's `MemberId`;
  a member asking for another member's data gets 403 (see `OwnershipTests`).
- Changing the hashing parameters is a re-hash on next login, not a migration.

## Rejected alternatives

- **ASP.NET Core Identity.** Correct, but it brings its own tables, managers and
  conventions; the point of the exercise was to show the hash and the token, not to
  configure a framework.
- **Storing a plain or fast hash (MD5/SHA-1).** Would not survive a review, and a slow
  salted hash is four lines of code.