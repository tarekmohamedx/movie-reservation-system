# Handoff — Movie Reservation System

## State

Backend Phase 1. **Sprints 1–6 complete.** Sprint 7 (cancellations, admin cancel,
auto-reschedule, notifications) is next.
Planning is closed; `Requirements.md` and `Decision-Log.md` are the source of truth for rules.

## Done

**Planning**
- Requirements + decision log finalised: A1–A4 approved, C1–C37 confirmed, D1–D14 derived,
  U1–U14 resolved, remaining details deferred to design/implementation stages.
- Planning audit applied: `Expired` is the only failure status (`Released` removed);
  cancellation grace period = 30 minutes; price + currency stored on **Showtime** (U14,
  Requirements.md updated to match).

**Sprint 1 — data model, migrations, seed admin, TMDB client**
- Solution `src/MovieReservationSystem.slnx` (Core / Infrastructure / Api), .NET 10.
- Entities: User, Role, Cinema, Hall, Seat, Movie, Genre, MovieGenre, Showtime,
  Reservation, ReservationSeat, ReservationStatus, Payment, NotificationOutbox.
- `InitialCreate` migration; seed admin (C13); `TmdbClient` (get by id, search, poster URL).

**Sprint 2 — auth & authorization**
- `POST /account/signup`, `POST /account/login` (JWT with role claims), password hashing.
- `POST /users/{id}/promote` — Admin only (C3).

**Sprint 6 — payment + status transitions**
- `POST /payments/{reservationId}/receive` (Admin, D14): records an offline receipt
  (U10 phase 1) and promotes Pending → Confirmed (U3); `GET /payments/{reservationId}`
  for owner/admin. Conditional status update cannot be overwritten by the expiry worker.
- `POST /payments/{reservationId}/fail` (Admin, C26): records failure, sets `Expired`,
  releases seats (D6) and logs a `PaymentFailed` attempt (U13).
- `PendingExpiryWorker` now uses a conditional `ExecuteUpdate` and logs `PendingExpired`.
- `Payment` extended with receipt/audit fields; `BookingAttempt.ReservationId` added.
- Migration `Sprint6_Payments`. Revenue = locked seat prices of confirmed reservations (D11).

**Sprint 5 — reservation flow**
- `GET /movies?date=YYYY-MM-DD` (C8) returns movies with their showtimes for that UTC date.
- `GET /showtimes/{id}/seats` (C9/C12/D9) lists every hall seat with `isAvailable`.
- `POST /reservations` claims one or more seats atomically as `Pending` with a 10-minute
  hold (A1/A4/C25); all-or-nothing; 409 + taken seat IDs on conflict (U2).
- DB-level uniqueness (A2/A3/D13): filtered unique index on
  `(SeatId, ShowtimeId) WHERE ReleasedAt IS NULL`; `ReleasedAt` is set on Cancel/Expire.
- `GET /reservations` (status filter), `GET /reservations/{id}`, `DELETE /reservations/{id}`
  (C31/D7 — until 30 min before start). U12: admins cannot book.
- `PendingExpiryWorker` (5 s poll) marks unpaid holds `Expired` and releases seats (C26/D6).
- `BookingAttempts` table records `already_taken` attempts for the Sprint 8 report (U13).
- Migration `Sprint5_ReservationHolds`.

**Sprint 4 — showtimes + conflict rules**
- `ShowtimeService` (ValidateNewShowtime, BlocksOverlap, D10 25-min break) and
  `ShowtimeController` (create/list/get/delete).
- Conflict rejection within a hall: overlapping blocks, missing breaks (C20);
  next showtime ≥ previous start + duration + 25 min (D10).
- Showtime start must sit inside the movie's per-cinema availability window (C17).
- `Showtime` carries price + currency per U14.

**Sprint 3 — cinemas, halls, seat generation, movies, genres, availability**
- `MovieAvailability` entity + `Sprint3_MovieAvailability` migration (C17).
- `HallService.GenerateSeats` — seats generated from `rowSizes` or `rows` × `seatsPerRow`;
  row labels A–Z, labels `A1..E4` (C14).
- Movies: create from TMDB id or search by name, admin-supplied fields override TMDB (C16),
  availability windows required (C17), soft delete (C22).
- NuGet audit warnings fixed (see `docs/Security_issues.md`): Microsoft.OpenApi 2.0.0 → 2.7.5,
  System.Security.Cryptography.Pkcs/Xml 9.0.4/9.0.0 → 9.0.23. Build is now 0 warnings.

### Endpoints available

| Method | Route | Access |
|---|---|---|
| POST | `/account/signup`, `/account/login` | anonymous |
| POST | `/users/{id}/promote` | Admin |
| GET | `/cinemas`, `/cinemas/{id}` | anonymous |
| POST/PUT/DELETE | `/cinemas`, `/cinemas/{id}` | Admin |
| GET | `/cinemas/{cinemaId}/halls`, `/halls/{id}` | anonymous |
| POST | `/cinemas/{cinemaId}/halls` | Admin |
| DELETE | `/halls/{id}` | Admin |
| GET | `/genres` | anonymous |
| POST/DELETE | `/genres`, `/genres/{id}` | Admin |
| GET | `/movies`, `/movies/{id}` | anonymous |
| GET | `/movies/tmdb/search?query=` | Admin |
| POST/PUT/DELETE | `/movies`, `/movies/{id}` | Admin |
| GET | `/showtimes`, `/showtimes/{id}`, `/showtimes/{id}/seats` | anonymous |
| POST/DELETE | `/showtimes`, `/showtimes/{id}` | Admin |
| GET | `/movies?date=YYYY-MM-DD` | anonymous |
| GET/POST | `/reservations` | authenticated user (admin: view only) |
| GET/DELETE | `/reservations/{id}` | owner or Admin |
| GET | `/payments/{reservationId}` | owner or Admin |
| POST | `/payments/{reservationId}/receive`, `/payments/{reservationId}/fail` | Admin |
| GET | `/health` | anonymous |
| GET | `/tmdb/movies/{id}` | anonymous (dev/debug only) |

### Verified (2026-11-28, local run against LocalDB)

`dotnet build` → 0 warnings, 0 errors. Smoke test results (Sprints 3–6):

**Sprint 3**
- cinema create → 201; hall `rows=5, seatsPerRow=4` → 20 seats `A1..E4`;
  hall `rowSizes=[8,10,8]` → 26 seats; hall `rows=0` → 400 `"rows must be at least 1."`
- movie by TMDB id 550 → title/runtime/poster/genres pulled; availability window stored.
- movie without availability → 400; inverted window → 400; admin override (title/duration/
  genres) beats TMDB values.
- soft delete → 204, then `GET /movies/{id}` → 404 and the movie leaves the list.
- regular user creating a cinema → 403; duplicate genre → 409.

**Sprint 4**
- showtime create (inside availability window) → 201.
- overlapping start → 400 `"Showtime conflicts with an existing showtime in this hall..."`.
- missing break (only 10 min after movie ends) → 400 (same message).
- sequential showtime (start + duration + 25 min) → 201.
- start outside availability window → 400 `"Showtime start is outside the movie's availability window."`.
- movie not available at that cinema → 400 `"Movie is not available at this cinema."`.
- non-admin creating showtime → 403.
- `GET /showtimes?hallId=`, `?date=` filters work; delete without reservations → 204, then GET → 404.

**Sprint 5**
- filtered unique index exists in LocalDB (`sys.indexes`, `is_unique=1`, `has_filter=1`).
- 2-seat booking → 201 `Pending`, `expiresAt` ≈ +10 min, `totalPrice` = locked showtime price.
- double-book → 409 with `takenSeatIds` + `takenSeats`; `BookingAttempts(already_taken)` row stored.
- simultaneous requests for one seat → one 201 and one 409.
- ticket GET: owner 200, other user 404, admin 200; admin `POST /reservations` → 403 (U12).
- duplicate seat IDs / seat from another hall → 400.
- cancel → 204, seats released, second cancel → 400; forced expiry → `Expired` (3) +
  `ReleasedAt` set, seat re-bookable → 201.
- `dotnet build` → 0 warnings, 0 errors.

**Sprint 6**
- user `receive` → 403; invalid receipt → 400; admin `receive` → 201 `Received` and
  reservation → `Confirmed` (1); second receive → 409.
- `GET /payments/{reservationId}` → 200 for owner and admin.
- payment `fail` → 200 `Failed`, reservation → `Expired` (3), seats released,
  `BookingAttempts(Reason=3)` logged.
- forced timeout → `Expired`, `BookingAttempts(Reason=4)` logged, seats released;
  late `receive` → 409 with no payment row created.
- revenue SQL over confirmed locked prices works (D11).

## Decisions captured during implementation

- Stack: .NET 10 + SQL Server (EF Core, LocalDB for dev).
- Ticket price + currency on **Showtime** (`Showtime.Price`, `Showtime.Currency`), not Movie — U14.
- TMDB API key lives in the `Tmdb__ApiKey` environment variable, never in the repo.
- Notifications: outbox table + SMTP (Sprint 7).
- Availability windows are mandatory on movie create/edit (C17).
- D13: DB-level uniqueness via denormalised `ShowtimeId` + nullable `ReleasedAt` on
  `ReservationSeat`, filtered index `(SeatId, ShowtimeId) WHERE ReleasedAt IS NULL`.
  SQL Server filtered indexes cannot join to `Reservation.Status`; the release mark
  encodes the active states of D12 without changing A2/A3.
- D14: phase-1 offline receipts are admin-recorded (`receive` / `fail`); conditional
  status updates stop the expiry worker overwriting a confirmation. Self-confirmation
  by a user would bypass the payment gate (U3); U10 phase 2 remains open.

## Known issues / open items

1. **C21 auto-shift is not implemented yet** (planned for Sprint 7). Until then, editing a
   movie's duration does not move existing showtimes. Sprint 4 introduces showtimes, so
   between Sprint 4 and Sprint 7 this is a real gap — do not forget it.
2. **U5 (block movie/showtime edits when active bookings exist)** is not implemented;
   planned with Sprint 7 cancellation work.
3. Deferred by decision: U4 money rounding (design), U8 refund/dispute edge cases and
   U10 payment gateway (implementation).
4. `docs/Test_scenarios.md` still covers Sprint 1 only; Sprints 3–6 were verified by the
   smoke tests above, not by a written scenario list.
5. Dev LocalDB now contains smoke-test data: cinema `Cairo Festival City` (and `Maadi Mall`),
   halls `Hall 1` (5×4) and `Hall 2` (8,10,8), movies `Fight Club` (+ soft-deleted
   `Fight Club (Director Cut)`), genre `IMAX Only`, showtimes for Fight Club on 2026-11-30,
   Pending/Confirmed/Expired/Cancelled test reservations, payment receipts, and
   `BookingAttempts` rows, plus throwaway `user#####` accounts. Delete or reuse as you like.
6. The TMDB key was pasted in chat once — rotate it at themoviedb.org if that transcript is shared.

## Next

**Sprint 7 — cancellations, admin cancel, auto-reschedule, notifications (C30–C33, C36)**
- Extend `ReservationController` with admin actions; user cancellation already exists
  (C31/D7) and now needs refund status for confirmed tickets (U8 offline receipts).
- `AdminCancelShowtime` → affected reservations `ShowtimeCancelled` + outbox messages (C32).
- `AdminChangeDuration` → auto-shift conflicting showtimes (C21), reservations follow,
  admins + users notified (C36); U5 blocks edits with active bookings.
- Notification outbox + SMTP worker (delivery mechanism per plan).
- Out of scope: dispute/refund edge cases (U8), phase-2 gateway (U10), reports (Sprint 8).
