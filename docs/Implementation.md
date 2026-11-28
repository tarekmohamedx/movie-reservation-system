# Implementation — Movie Reservation System (greenfield)

8 dependency-ordered sprints of 2–4 hours. Decisions baked in (user answers):
stack = .NET + SQL Server; notifications = outbox table + SMTP email; ticket price
+ currency stored on Showtime (confirmed 2026-11-28 as U14 — Requirements.md §Ticket Price
updated to match); TMDB integration in Sprint 1;
availability windows required on movie-at-cinema; seed admin = dev credentials.

## Sprint 1 — Data model, migrations, seed admin, TMDB client — 2–4h

**Status: done.**

- **Goal:** Greenfield .NET solution skeleton; complete persistent data model;
  migrations against SQL Server; seed admin (C13); TMDB client module ready.
- **Files/modules:**
  - `src/MovieReservationSystem.sln`
  - `src/MovieReservationSystem.Core/MovieReservationSystem.Core.csproj`
  - `src/MovieReservationSystem.Core/Entities/User.cs`, `Role.cs`, `Cinema.cs`,
    `Hall.cs`, `Seat.cs`, `Movie.cs`, `Genre.cs`, `MovieGenre.cs`, `Showtime.cs`
    (price + currency), `Reservation.cs`, `ReservationSeat.cs`, `Payment.cs`,
    `NotificationOutbox.cs`
  - `src/MovieReservationSystem.Infrastructure/MovieReservationSystem.Infrastructure.csproj`
  - `src/MovieReservationSystem.Infrastructure/Persistence/MovieReservationDbContext.cs`
  - `src/MovieReservationSystem.Infrastructure/Persistence/Migrations/*` (InitialCreate)
  - `src/MovieReservationSystem.Infrastructure/Seed/SeedAdminService.cs`
  - `src/MovieReservationSystem.Infrastructure/External/TmdbClient.cs`
    + `appsettings.json` (`TmdbOptions`: ApiKey, BaseUrl)
  - `src/MovieReservationSystem.Api/MovieReservationSystem.Api.csproj`, `Program.cs`
- **Definition of Done:** `dotnet build` passes; `dotnet ef database update` applies;
  admin user seeded with valid dev credentials (C13); `TmdbClient.Fetch(id)` returns
  mapped fields for a valid TMDB id, 404 for invalid id.
- **Out of scope:** Auth flows, business logic, TMDB persistence flow, reports.

## Sprint 2 — Auth & authorization (C1, C2, C3) — 3–4h

**Status: done.**

- **Goal:** Sign up / log in (C1); password hashing + JWT tokens; role claims;
  admin-only guards; admin promotion restricted to admins (C2, C3).
- **Files/modules:**
  - `src/MovieReservationSystem.Api/Controllers/AccountController.cs`
  - `src/MovieReservationSystem.Api/Controllers/UserController.cs`
  - `src/MovieReservationSystem.Api/Services/TokenService.cs`
  - `src/MovieReservationSystem.Api/Services/PasswordHasher.cs`
  - `src/MovieReservationSystem.Api/Services/AuthService.cs`
  - `src/MovieReservationSystem.Api/Middleware/RoleGuardMiddleware.cs`
    + authorization handlers (admin-only, promote-only)
  - `src/MovieReservationSystem.Api/Program.cs` (auth/JWT wiring)
  - `appsettings.json` (JWT keys)
- **Definition of Done:** `POST /account/signup` → 200; `POST /account/login` → 200
  + token; protected endpoints → 401 without token; admin endpoints → 403 for users;
  `POST /users/{id}/promote` → 403 for non-admins (C3).
- **Out of scope:** Password policy, email confirmation, MFA, brute-force limiting,
  refresh tokens (decide during implementation).

## Sprint 3 — Cinemas, halls, seat generation, movies, genres, availability — 3–4h

**Status: done (2026-11-28).** Seats generated from `rowSizes` or `rows` × `seatsPerRow`;
`MovieAvailability` entity + migration added.

- **Goal:** Admin CRUD cinematic structure (C14); hall creation with generated seats
  from rows × seats-per-row (C14, C19); movies with title/description/poster/duration/
  genres/release date + TMDB pull, admin edits override external data (C15, C16);
  per-cinema movie availability, required on movie add/edit (C17).
- **Files/modules:**
  - `src/MovieReservationSystem.Api/Controllers/CinemaController.cs`
  - `src/MovieReservationSystem.Api/Controllers/HallController.cs`
  - `src/MovieReservationSystem.Api/Controllers/MovieController.cs` (admin add/edit)
  - `src/MovieReservationSystem.Api/Controllers/GenreController.cs`
  - `src/MovieReservationSystem.Core/Services/HallService.cs` (seat generation)
- **Definition of Done:** cinema add → 200; hall add `rows=5, seatsPerRow=4` →
  20 seats generated with names (A1–A5, B1–B5, …); hall with 0 rows/seats → 400;
  movie add via TMDB id → 200 with TMDB fields, admin overrides stored per C16;
  movie add without availability → 400.
- **Out of scope:** TMDB persistence flow, user browsing (C8 — Sprint 5).

## Sprint 4 — Showtimes + conflict rules (C17, C18, C20, D10) — 3–4h

**Status: done (2026-11-28).** `ShowtimeService` (ValidateNewShowtime, BlocksOverlap, D10
25-min break), `ShowtimeController` (create/list/get/delete), availability-window and
conflict checks verified by smoke test.

- **Goal:** Admin creates showtimes (movie + hall + start; C18); conflict rejection
  within a hall — same start, overlapping duration, missing breaks (C20);
  D10: next showtime in hall ≥ previous start + duration + 25 min; C17: showtime
  start must be within the required movie-at-cinema availability window.
- **Files/modules:**
  - `src/MovieReservationSystem.Api/Controllers/ShowtimeController.cs`
  - `src/MovieReservationSystem.Core/Services/ShowtimeService.cs`
    (`ValidateNewShowtime`, `ValidateAvailability`)
- **Definition of Done:** conflicting insert in same hall → 400 with reason;
  valid insert → 201; start outside availability window → 400.
- **Out of scope:** Auto-shift of showtimes on duration change (C21 — Sprint 7).

## Sprint 5 — Reservation flow (C8, C9, C12, A1, A2, A3, A4, D12, U2, C26, D6) — 4h

**Status: done (2026-11-28).** `Sprint5_ReservationHolds` migration; seat availability,
atomic multi-seat Pending holds, DB-level uniqueness, 409 on taken seats, expiry worker
and user cancellation verified by smoke test + concurrent-race check.

- **Goal:** User fetch movies + showtimes per date (C8); seat availability per
  showtime (C9, C12); user selects seats, creates all-or-nothing reservation with
  10-min Pending hold (A1, A4, C25, D12); DB-level no-double-booking
  (A2/A3 — conditional unique index in this sprint's migration); double-book →
  HTTP 409 listing taken seats (U2); expiry → seats released back (C26, D6).
- **Files/modules:**
  - `src/MovieReservationSystem.Api/Controllers/MovieController.cs`
    (add `ListForDate`, C8)
  - `src/MovieReservationSystem.Api/Controllers/ReservationController.cs`
    (`ListMyReservations` with status filters, C34; `CreateReservation`;
    `CancelReservation`, C31/D7)
  - `src/MovieReservationSystem.Core/Services/SeatAvailabilityService.cs`
  - `src/MovieReservationSystem.Core/Services/ReservationService.cs`
  - `src/MovieReservationSystem.Api/Jobs/PendingExpiryWorker.cs`
  - Migration `Sprint5_ReservationHolds`: `ShowtimeId` + `ReleasedAt` on
     `ReservationSeats`, `BookingAttempts` table, filtered unique index
     `(SeatId, ShowtimeId) WHERE ReleasedAt IS NULL` (D13; A2/A3/D12,
     active = Pending/Confirmed)
   - `src/MovieReservationSystem.Core/Entities/BookingAttempt.cs` (U13)
- **Definition of Done:** booking creates Reservation + ReservationSeat rows
  atomically (A4), status `Pending`, expires in 10 min; expired → seats released;
  concurrent double-book of one seat → one 409 (U2) + one success (A2/A3).
- **Verified:** `GET /movies?date=`, `GET /showtimes/{id}/seats`, 2-seat hold → 201,
  double-book → 409 with taken IDs + `already_taken` attempt logged, ticket visibility
  owner/admin 200 vs other user 404, duplicate/wrong-hall seats → 400, admin booking →
  403 (U12), cancel → 204 + seats released, forced expiry → `Expired` + seats released,
  re-book released seat → 201, simultaneous requests → 201 + 409.
- **Out of scope:** Payment transitions (Sprint 6), admin cancel (Sprint 7),
  notifications (Sprint 7), reports (Sprint 8).

## Sprint 6 — Payment + status transitions (C25, C26, U3, U10) — 4h

**Status: done (2026-11-28).** `Sprint6_Payments` migration; admin-only offline receipts
(D14) confirm Pending → Confirmed, payment failure/timeout → Expired with seats released,
verified by smoke test.

- **Goal:** Payment receipt recorded (U10 phase 1 — offline receipts); payment →
  Confirmed (U3); timeout → Expired (C26); Expired releases seats (D6).
- **Files/modules:**
  - `src/MovieReservationSystem.Api/Controllers/PaymentController.cs`
  - `src/MovieReservationSystem.Core/Entities/Payment.cs` (receipt fields, D11)
  - `src/MovieReservationSystem.Core/Services/PaymentService.cs`
  - `src/MovieReservationSystem.Api/Jobs/PendingExpiryWorker.cs` (updated:
     conditional expiry + `PendingExpired` attempt)
   - `BookingAttempt.Reason` extended with `PaymentFailed` / `PendingExpired`
   - Migration `Sprint6_Payments`: receipt/audit fields on `Payments`,
     `BookingAttempts.ReservationId`
- **Definition of Done:** mark-payment-received → reservation `Confirmed`;
  auto-expire → `Expired` + seats released; receipt created for every payment;
  revenue derivable from confirmed tickets (D11).
- **Verified:** user receive → 403, invalid receipt → 400, admin receive → 201 +
  `Confirmed`, second receive → 409, payment GET owner/admin → 200, payment fail →
  `Failed` + reservation `Expired` + seats released + `PaymentFailed` attempt,
  worker timeout → `Expired` + `PendingExpired` attempt, late receive → 409 with no
  payment row, revenue = sum of locked prices of confirmed seats.
- **Out of scope:** Admin showtime cancellation/refunds (Sprint 7); phase-2
  payment gateway (U10), dispute handling (U8).

## Sprint 7 — Cancellations, admin cancel, auto-reschedule, notifications (C30–C33, C36) — 4h

**Status: done (2026-11-28).** `Sprint7_Cancellations_Notifications` migration; user cancel
refunds, soft showtime cancellation, duration-change auto-shift with availability guard,
U5 edit/delete block, and outbox + SMTP delivery verified by smoke test.

- **Goal:** User cancel per policy (C31, D7 — allowed until 30 min before start,
  rejected after); admin cancel showtime (C32) with user-choice flow (C33) and
  full-refund path (U8 offline); auto-shift showtimes after duration change
  (C21) with admin + user notifications (C36); outbox + SMTP notification pipeline.
- **Files/modules:**
  - `src/MovieReservationSystem.Api/Controllers/ReservationController.cs`
    (confirmed-ticket refund on user cancel; cancelled-showtime booking guard)
  - `src/MovieReservationSystem.Api/Controllers/ShowtimeController.cs`
    (`POST /showtimes/{id}/cancel`, cancelled-showtime projections)
  - `src/MovieReservationSystem.Api/Controllers/MovieController.cs`
    (duration-change auto-shift via `PUT /movies/{id}`, U5 guard, shifted response)
  - `src/MovieReservationSystem.Core/Services/ShowtimeShiftService.cs` (C21/D10,
    forward-only per-hall plan + C17 availability guard)
  - `src/MovieReservationSystem.Infrastructure/Notifications/NotificationOutboxService.cs`
    (C36 message templates + JSON payload context)
  - `src/MovieReservationSystem.Infrastructure/EmailSender.cs` + `SmtpOptions`
  - `src/MovieReservationSystem.Api/Jobs/NotificationDeliveryWorker.cs`
  - `src/MovieReservationSystem.Api/Program.cs` (notification/SMTP DI + hosted worker)
  - Migration `Sprint7_Cancellations_Notifications`: `Showtime.IsCancelled/CancelledAt`,
    Payment refund fields (`decimal(18,2)`), outbox recipient/subject/body/attempts/index
- **Definition of Done:** user cancel within window → `Cancelled`, seats released,
  full refund recorded; cancel after window → 400 (D7); admin cancel → showtime-cancelled
  reservations + refunds + notification messages queued via outbox; duration change →
  shifted showtimes, reservations follow, admin + users notified; a shift outside
  availability rejects the update (400).
- **Verified:** user cancel of Confirmed → 204, `Cancelled`, `IsRefunded=true`, full
  amount, seats released; cancel 25–29 min before start → 400; admin cancel → 200 with
  counts, reservations `ShowtimeCancelled`, refund + seats released, one
  `UserShowtimeCancelled` outbox row, re-book → 400, second cancel → 409; duration 60 →
  150 shifted a later showtime by exactly +55 min (D10), reservation stayed attached and
  `Pending`, one user notice + admin notices queued; U5 non-duration edit and movie delete
  with active bookings → 400 both; shift past `AvailableUntil` → 400 with no duration
  change persisted; outbox rows remain `Pending` with no SMTP host configured.
  `dotnet build` → 0 warnings, 0 errors.
- **Out of scope:** Dispute/refund reversal edge cases (U8 open detail); phase-2
  gateway (U10); admin reports (Sprint 8).

## Sprint 8 — Admin reports & reservations view (C11, C35, D11, U13) — 3–4h

**Status: done (2026-11-28).** `ReportController` (capacity/revenue/failed-booking-attempts)
and `AdminReservationController` (all reservations view) added; admin-only (403 for
non-admins); verified by smoke test.

- **Goal:** Admin reporting per C35/D11: seats reserved/available per showtime
  (C35); revenue = sum of locked ticket prices of confirmed reservations (D11);
  failed booking attempts incl. `already_taken` (U13); admin reservations
  management view (C11).
- **Files/modules:**
  - `src/MovieReservationSystem.Api/Controllers/ReportController.cs`
    (`GET /reports/capacity`, `/reports/revenue`, `/reports/failed-booking-attempts`)
  - `src/MovieReservationSystem.Api/Controllers/AdminReservationController.cs`
    (`GET /admin/reservations`)
  - `src/MovieReservationSystem.Api/Contracts/ReportContracts.cs`,
    `ReservationContracts.cs` (AdminReservationResponse)
- **Definition of Done:** `GET /reports/capacity` → per showtime reserved/available (C35);
  `GET /reports/revenue` → D11 sum (grouped by currency + showtime);
  `GET /reports/failed-booking-attempts` → includes `already_taken` (U13) and other
  `BookingFailureReason` values; `GET /admin/reservations` → all reservations (admin only).
- **Verified:** capacity → 2 reserved / 24 available on a 2-seat confirmed booking;
  revenue → 200 for that showtime, totals grouped by currency; failed attempts →
  `already_taken` and `PaymentFailed` present and filterable by reason; admin
  reservations → count 2 with owner username; non-admin → 403 on both report and
  admin-reservation endpoints. `dotnet build` → 0 warnings, 0 errors.
- **Out of scope:** CSV export of reports; ad-hoc querying; phase-2 gateway (U10);
  refund disputes (U8).

## Overall DoD (across sprints)

- `dotnet build` clean, `dotnet test` passing (unit tests added per sprint where
  feasible), migration applies cleanly, seed admin works, smoke test of the
  full booking flow (Sprints 5–8: holds, payments, cancellation/reschedule, reporting) passes.

## Phase 2 (deferred) — React frontend

Frontend UI is out of scope for Phase 1 (Requirements.md "Outside the initial
scope"). Deferred to later sprints after Sprint 8, using React (Vite + React)
consuming the .NET API: auth (signup/login), movie/showtime browsing, seat
selection, reservations, admin flows. Sprints 9–11 to be planned once backend
is stable.
