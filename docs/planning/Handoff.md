# Handoff — Movie Reservation System

## State

**Sprints 1–13 complete** (backend + React frontend), and Phase 3 infrastructure/
verification work is in progress: Sprint 14 (Docker + config hygiene, D25) and Sprint 15
(concurrency/stress suite, D26) are implemented. The real payment provider (Sprint 16)
and deployment (Sprint 17) remain gated on human decisions. Planning is closed;
`Requirements.md` and `Decision-Log.md` are the source of truth for rules.

## Done

**Planning**
- Requirements + decision log finalised: A1–A4 approved, C1–C37 confirmed, D1–D20 derived
  at planning (D21–D26 added during implementation), U1–U14 resolved, remaining details
  deferred to design/implementation stages.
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

**Sprint 7 — cancellations, admin cancel, auto-reschedule, notifications**
- User cancellation of a Confirmed ticket records a full offline refund on the original
  Payment (U8/D16); Pending holds just release seats (D6).
- `POST /showtimes/{id}/cancel` (Admin, C32): soft-cancels the showtime (D15), sets affected
  Pending/Confirmed reservations to `ShowtimeCancelled`, releases seats, refunds confirmed
  payments, and queues one user notification per affected user (C36). Re-booking is blocked;
  a second cancel → 409.
- Duration change via `PUT /movies/{id}` now auto-shifts conflicting future showtimes in
  all halls used by that movie (C21/D10, D17): forward-only, per hall, using each showtime's
  own duration + 25-min break. Reservations follow the showtime by Id (C33); admin + users
  are queued for notification. A shift outside C17 availability is rejected (400).
- U5 (D18): movie edits/deletes with active bookings → 400; duration change stays allowed
  as the approved C21 reschedule path. Showtime delete already refuses showtimes with any
  reservations.
- Outbox + SMTP delivery: `NotificationOutboxService` queues rows in the causing
  transaction; `NotificationDeliveryWorker` drains via `EmailSender`, marking Sent/Failed
  with attempts (C36/D19). No SMTP host in dev → rows remain Pending for inspection.
- Migration `Sprint7_Cancellations_Notifications` (Showtime.IsCancelled/CancelledAt,
  Payment refund fields, outbox recipient/subject/body/attempts/index).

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
- NuGet audit warnings fixed (see `docs/security/Security_issues.md`): Microsoft.OpenApi 2.0.0 → 2.7.5,
  System.Security.Cryptography.Pkcs/Xml 9.0.4/9.0.0 → 9.0.23. Build is now 0 warnings.

**Sprint 14 — Docker + config hygiene (D25)**
- `docker-compose.yml` (SQL Server 2022 + API + nginx web), multi-stage Dockerfiles,
  `frontend/nginx.conf`, `.dockerignore` files, `.env.example` (tracked) + `.env`
  (ignored), and `Cors:AllowedOrigins` config. Container run pending Docker install.

**Sprint 15 — concurrency/stress suite (D26)**
- `tests/StressHarness` (.NET 10 console) + `tests/stress/run-stress.ps1` /
  `expired-hold.ps1` against isolated LocalDB `MovieReservationSystemStress`.
- All five scenarios passed (1 winner per contested seat, no partial bookings, safe
  expiry/charge race, idempotent webhook replay, 600-request burst with 0 errors).
  Runbook `docs/testing/Stress-Testing.md`; results `docs/testing/Stress-Test-Report.md`.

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
| POST | `/showtimes`, `/showtimes/{id}/cancel` | Admin |
| DELETE | `/showtimes/{id}` | Admin |
| GET | `/movies?date=YYYY-MM-DD` | anonymous |
| GET/POST | `/reservations` | authenticated user (admin: view only) |
| GET/DELETE | `/reservations/{id}` | owner or Admin |
| GET | `/payments/{reservationId}` | owner or Admin |
| POST | `/payments/{reservationId}/receive`, `/payments/{reservationId}/fail` | Admin |
| GET | `/health` | anonymous |
| GET | `/tmdb/movies/{id}` | anonymous (dev/debug only) |
| GET | `/reports/capacity`, `/reports/revenue`, `/reports/failed-booking-attempts` | Admin |
| GET | `/admin/reservations` | Admin |

### Verified (2026-11-28, local run against LocalDB)

`dotnet build` → 0 warnings, 0 errors. Smoke test results (Sprints 3–8):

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

**Sprint 7**
- user cancel of Confirmed → 204, status `Cancelled` (2), `IsRefunded=true`, full amount,
  seats released; cancel 25–29 min before start → 400 (D7).
- admin cancel → 200 with counts; reservations → `ShowtimeCancelled` (4), refund + seats
  released, one `UserShowtimeCancelled` outbox row, re-book → 400, second cancel → 409.
- duration 60 → 150 shifted a later showtime by exactly +55 min (D10), reservation stayed
  attached and `Pending`, one user notice + admin notices queued.
- U5: non-duration edit and movie delete with active bookings → 400 (both).
- shift past `AvailableUntil` → 400 with no duration change persisted (C17).
- outbox rows stay `Pending` with no SMTP host configured; no rows were sent.
- `dotnet build` → 0 warnings, 0 errors.

**Sprint 8**
- `GET /reports/capacity` → per showtime reserved/available; a 2-seat confirmed booking
  shows reserved=2, available=capacity-2; non-admin → 403.
- `GET /reports/revenue` → D11 sum grouped by currency and showtime; confirmed seats
  only (cancelled/expired excluded).
- `GET /reports/failed-booking-attempts` → includes `already_taken` and `PaymentFailed`
  (U13); filterable by reason (int), showtime, user, date range.
- `GET /admin/reservations` → all reservations with owner identity; filterable by
  status, user, showtime, movie, date; non-admin → 403.
- `dotnet build` → 0 warnings, 0 errors.

## Decisions captured during implementation

- Stack: .NET 10 + SQL Server (EF Core, LocalDB for dev).
- Ticket price + currency on **Showtime** (`Showtime.Price`, `Showtime.Currency`), not Movie — U14.
- TMDB API key lives in the `Tmdb__ApiKey` environment variable, never in the repo.
- Notifications: outbox table + SMTP delivery (`NotificationDeliveryWorker`), with no SMTP
  host configured in dev (rows remain Pending).
- Availability windows are mandatory on movie create/edit (C17).
- D13: DB-level uniqueness via denormalised `ShowtimeId` + nullable `ReleasedAt` on
  `ReservationSeat`, filtered index `(SeatId, ShowtimeId) WHERE ReleasedAt IS NULL`.
  SQL Server filtered indexes cannot join to `Reservation.Status`; the release mark
  encodes the active states of D12 without changing A2/A3.
- D14: phase-1 offline receipts are admin-recorded (`receive` / `fail`); conditional
  status updates stop the expiry worker overwriting a confirmation. Self-confirmation
  by a user would bypass the payment gate (U3); U10 phase 2 remains open.
- D15: showtime cancellation is soft (`IsCancelled`/`CancelledAt`) so history survives;
  affected active reservations become `ShowtimeCancelled`, seats released.
- D16: U8 full refunds are recorded on the original Payment (`IsRefunded`, amount, time,
  reason) for user cancellation of Confirmed tickets and admin showtime cancellation.
  Reversals/disputes remain open.
- D17: C21 shifts forward only, per hall, using each showtime's own duration + 25 min;
  reservations follow by Id; a shift outside C17 availability rejects the update.
- D18: U5 blocks movie edits/deletes with active bookings, but the duration change is the
  approved C21 path and stays allowed (reconciles U5 with C21/C33).
- D19: outbox payload carries recipient/subject/body + JSON context; the worker marks
  Sent/Failed with attempts. No SMTP host → no delivery attempt (dev inspection).
- D20: Sprint 8 reporting aggregates from existing tables (no new schema): capacity =
  hall seat count minus active holds; revenue = sum of PriceLocked on Confirmed
  reservations (D11); failed attempts = all BookingAttempt rows (U13). Admin-only.
- D25: Sprint 14 reproducible stack — `docker-compose.yml` (SQL Server 2022 + API +
  nginx web), multi-stage Dockerfiles, env-based config (`Section__Key`), and a
  configurable `Cors:AllowedOrigins` list. `.env` is ignored; `.env.example` is tracked.
  Migrations + admin seed run at API startup, so the container bootstraps itself.
- D26: Sprint 15 concurrency/stress suite — `tests/StressHarness` (.NET 10 console,
  50 users) + `tests/stress/run-stress.ps1` against an isolated LocalDB database
  `MovieReservationSystemStress` (dropped/recreated per run). Scenarios: same-seat
  race, overlapping multi-seat race, stale charge + worker expiry, 100× webhook replay,
  and a 600-request browse/seat burst. Runbook in `docs/testing/Stress-Testing.md`; results in
  `docs/testing/Stress-Test-Report.md`. Thresholds are test criteria, not business rules.

## Known issues / open items

1. Deferred by decision: U4 money rounding (design), U8 reversal/dispute edge cases and
   U10 phase-2 payment gateway (implementation). Phase-1 refunds are recorded as status
   only; no external money movement.
2. `docs/testing/Test_scenarios.md` still covers Sprint 1 only; Sprints 3–14 were verified by the
   smoke tests above, and Sprint 15 has its own suite/report (`docs/testing/Stress-Testing.md`,
   `docs/testing/Stress-Test-Report.md`).
3. EF Core emits a runtime `MultipleCollectionIncludeWarning` when projecting movies with
   genres, availabilities and showtimes; it is a performance hint, not a build warning.
4. Dev LocalDB now contains smoke-test data: cinema `Cairo Festival City` (and `Maadi Mall`),
   halls `Hall 1` (5×4), `Hall 2` (8,10,8) and `S7 Hall #####`, movies `Fight Club`
   (+ soft-deleted `Fight Club (Director Cut)`) and `S7 ...` test movies, genre `IMAX Only`,
   showtimes on 2026-11-30 and in 2027, Confirmed/Cancelled/Expired/`ShowtimeCancelled`
   reservations, payment receipts (some refunded), `BookingAttempts` and `NotificationOutboxes`
   rows, plus throwaway `s7u#####` accounts. Delete or reuse as you like.
5. The TMDB key was pasted in chat once — rotate it at themoviedb.org if that transcript is shared.
6. Docker Desktop is **not installed** on the dev machine, so the Sprint 14 compose
   stack has not been run end-to-end. Once installed: copy `.env.example` to `.env`
   (already present locally), then `docker compose up --build`; API on
   `http://localhost:5000`, web on `http://localhost:8080`.
7. The Sprint 15 stress suite is **local-only and not wired into CI**. It needs
   LocalDB and drops `MovieReservationSystemStress` by default; the Docker SQL Server
   run is still pending item #6.

## Next

Backend Phase 1 complete (Sprints 1–8). **All Sprint 13 work done** (gateway adapter +
sandbox charge/webhook, dispute open/resolve, admin seat-map) and the **whole frontend
refreshed to `docs/design/DESIGN-minimax.md`** with user payment and admin payments/seat-map
pages. A1–A4, C1–C37 and U1–U14 are unchanged; U10 real-provider choice and U8
chargeback/reversal handling remain open human decisions. All 13 sprints complete,
committed (`c7bcb51`) and pushed to `origin/master`.

**Phase 3:** Sprint 14 (Docker + config hygiene) is **implemented 2026-11-30** as D25 —
compose stack, multi-stage images, `.env`/`.env.example`, and configurable CORS. The
container run is **pending a Docker Desktop install** (see Known issues #6). Sprint 15
(concurrency/stress suite) is **implemented 2026-11-30** as D26 — all five scenarios
passed against the isolated `MovieReservationSystemStress` database (see
`docs/testing/Stress-Test-Report.md`). Sprints 16–17 remain planned: (16) real payment provider
**gated on U10/U8**, (17) cloud deployment **gated on target/domain/TLS/notification
decisions**. No business rules or decision statuses changed.
