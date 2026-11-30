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

## Phase 2 (planned) — Frontend + deferred backend work

Phase 1 backend is complete (Sprints 1–8). Phase 2 is not yet approved for
implementation; the sprints below are a PROPOSAL for human review. Nothing here
has been implemented. Phase 2 splits into two tracks: a React frontend (Sprints 9–11)
and finishing the deferred backend decisions (Sprints 12–13). Track A can run
independently of Track B.

### Track A — React frontend (Vite + React), consuming the .NET API

#### Sprint 9 — Frontend foundation (auth + shell) — 3–4h

**Status: done (2026-11-28).** Vite + React + TypeScript scaffolded in `frontend/`;
auth (signup/login), token storage, protected routes, layout, CORS on the API.
`npm run build` (tsc + vite) passes; `npm run dev` serves on :5173.

- **Goal:** Bootstrappable React app with routing, API client, and authentication.
- **Files/modules:**
  - `frontend/` Vite + React + TypeScript project (new)
  - `frontend/src/api/client.ts` (axios wrapper, base URL from `VITE_API_BASE_URL`, JWT attach, 401 handling)
  - `frontend/src/api/auth.ts` (signup/login calls)
  - `frontend/src/auth/AuthContext.tsx` (context + provider, token/user state)
  - `frontend/src/auth/ProtectedRoute.tsx` (auth + admin-only guards)
  - `frontend/src/components/Layout.tsx`
  - `frontend/src/pages/{LoginPage,SignupPage,HomePage}.tsx`
  - `frontend/src/App.tsx` (router), `main.tsx`
  - `src/MovieReservationSystem.Api/Program.cs` (CORS policy "Frontend")
- **Definition of Done:** `npm run dev` serves the app on :5173; signup + login work
  end-to-end against the API (verified via curl); protected routes redirect to login
  when unauthenticated; token persists in localStorage; CORS preflight returns 204
  with the frontend origin; `npm run build` (tsc + vite) passes with 0 errors.
- **Verified:** build 89 modules, 0 TS errors; API health 200; CORS preflight 204 for
  `http://localhost:5173`; signup→200 {id,username,email,role}; login→200 {token,user}.
- **Out of scope:** movie browsing, booking, admin flows (Sprints 10–11).

#### Sprint 10 — User booking flow (browsing + reservations) — 4h

**Status: done (2026-11-28).** MoviesPage (date filter, showtime chips), SeatSelectionPage
(seat grid, selection, booking), MyReservationsPage (list + cancel), wired to the API.
Design system (MiniMax) applied via `index.css` tokens + DM Sans. Also fixed a latent
backend bug: `GET /reservations` failed to translate (OrderByDescending on the projected
DTO); moved the sort to the source query.

- **Goal:** End-to-end user journey: browse → select showtime → pick seats → book → manage reservations.
- **Files/modules:**
  - `frontend/src/api/{movies,showtimes,reservations}.ts`
  - `frontend/src/pages/{MoviesPage,SeatSelectionPage,MyReservationsPage}.tsx`
  - `frontend/src/index.css` (MiniMax design tokens: DM Sans, colors, radii, spacing, pills, seat grid, cards)
  - `src/MovieReservationSystem.Api/Controllers/ReservationController.cs` (sort fix)
- **Definition of Done:** a user can browse movies for a date, pick a showtime, select
  seats, book (all-or-nothing), see the booking in "My reservations", and cancel
  within the 30-min window; 409 on taken seats surfaces the taken seat labels.
- **Verified:** end-to-end flow (login → movies → seats → book → list → cancel) passes
  against the API; `npm run build` (tsc + vite, 94 modules, 0 errors);
  `dotnet build` 0 warnings, 0 errors.
- **Out of scope:** admin flows (Sprint 11); payment gateway UI (U10).

#### Sprint 11 — Admin flows + reports UI — 4h

**Status: done (2026-11-28).** AdminLayout (sidebar nav) + pages: Dashboard, Genres,
Cinemas, Halls, Movies (with TMDB search), Showtimes, Reservations (all users, status
filter), Reports (capacity, revenue, failed attempts). Admin-only routes guarded by
ProtectedRoute. Verified against the API: genres 3, cinemas 2, showtimes 4,
reservations 34, reports populated; non-admin → 403. `npm run build` 104 modules, 0 errors.

- **Goal:** Admin dashboard covering management and reporting.
- **Files/modules:**
  - `frontend/src/components/AdminLayout.tsx`
  - `frontend/src/pages/admin/{AdminDashboard,AdminGenres,AdminCinemas,AdminHalls,AdminMovies,AdminShowtimes,AdminReservations,AdminReports}.tsx`
  - `frontend/src/api/admin.ts`
  - `frontend/src/index.css` (admin shell, tables, forms)
- **Definition of Done:** an admin can CRUD movies/genres/cinemas/halls/showtimes,
  cancel a showtime, view all reservations, and view all three reports; non-admin
  users cannot reach admin routes.
- **Verified:** genres 3, cinemas 2, showtimes 4, reservations 34, capacity 27,
  revenue 3 items, failed 20; non-admin → 403 on admin endpoints.
  `npm run build` 104 modules, 0 errors; `dotnet build` 0 warnings, 0 errors.
- **Out of scope:** CSV export (deferred), ad-hoc querying.

### Track B — Deferred backend work

#### Sprint 12 — Money + reports finishing (U4, CSV, ad-hoc) — 3–4h

**Status: done (2026-11-29).** U4 resolved (half-up to 2 decimals, D21); CSV export
(`?format=csv`) on all three reports; date-range (`from`/`to`) filters on capacity,
revenue and failed-attempts; `movieId` filter added to revenue/failed-attempts.
Frontend AdminReports: date-range inputs + Apply/Clear + Download CSV buttons.

- **Goal:** Resolve U4 and add report export/query conveniences.
- **Files/modules:**
  - `Requirements.md` / `Decision-Log.md` (U4 resolved, D21)
  - `src/MovieReservationSystem.Api/Controllers/ReportController.cs` (CSV export, date-range + movieId filters, ToCsv helper)
  - `frontend/src/api/admin.ts` (`downloadReportCsv`)
  - `frontend/src/pages/admin/AdminReports.tsx` (date filters + CSV download)
- **Definition of Done:** U4 rounding policy documented and applied consistently;
  `GET /reports/*?format=csv` returns CSV; ad-hoc date-range filters work on all three
  reports.
- **Verified:** capacity CSV 200 with header row; failed-attempts CSV 22 lines;
  revenue (Nov–Dec 2026) 3 items; failed (Nov–Dec 2026) 20; `dotnet build` 0 warnings,
  0 errors; `npm run build` 104 modules, 0 errors.
- **Out of scope:** payment gateway (Sprint 13); admin seat-map (U6).

#### Sprint 13 — Payment gateway + refund disputes + admin seat-map (U8, U10, U6) — 4h

**Status: done (2026-11-29).** Derived mechanisms only (D22–D24): an `IPaymentGateway`
adapter with a deterministic local `SandboxPaymentGateway`, user-facing
`POST /payments/{reservationId}/charge`, secret-validated gateway webhook, payment
dispute open/resolve/list endpoints, and `GET /showtimes/{id}/seat-map` for admins.
The real provider choice (U10) and chargeback/reversal handling (U8) remain open human
decisions. The whole frontend was refreshed to `docs/design/DESIGN-minimax.md` tokens — shared
UI primitives, consistent typography/spacing/cards/pills/tables across public and admin
surfaces, user payment flow, admin payments + seat-map pages. No niche controls or
decorative imagery were added.

- **Goal:** Phase-2 payment integration and the remaining open decisions.
- **Files/modules:**
  - `src/MovieReservationSystem.Core/Services/IPaymentGateway.cs`
  - `src/MovieReservationSystem.Infrastructure/Payments/SandboxPaymentGateway.cs`
  - `src/MovieReservationSystem.Api/Controllers/PaymentController.cs` (charge, webhook, disputes)
  - `src/MovieReservationSystem.Api/Controllers/ShowtimeController.cs` (seat-map)
  - `src/MovieReservationSystem.Infrastructure/Migrations/` (`Sprint13_GatewayAndDisputes`)
  - `frontend/src/components/ui.tsx` (PageHeader, SectionHeader, StatCard, FormCard, EmptyState, StatusBadge)
  - `frontend/src/index.css` (MiniMax tokens + primitives applied app-wide)
  - `frontend/src/pages/admin/{AdminPayments,AdminSeatMap}.tsx`
  - `frontend/src/api/payments.ts` (`chargeReservation`, disputes)
- **Definition of Done:** a gateway adapter confirms a Pending hold end-to-end in the
  local sandbox; disputes/refunds are recorded against the original payment; admin
  seat-map returns an occupancy grid; UI follows the MiniMax design system throughout.
- **Verified:** see commit smoke test — charge → Confirmed, webhook idempotency, dispute
  open/resolve, seat-map occupancy, `dotnet build` 0 warnings/errors, `npm run build`
  0 errors.
- **Out of scope:** real payment provider credentials, chargebacks/reversals, seat tiers.

### Cross-cutting / non-functional (any sprint)

- CI: build + smoke test on push (not yet scheduled).
- Rotate the dev TMDB key (it was pasted in chat once).
- Unit tests for services (folded into the Sprint 15 proposal below).

### Approval required

This plan does NOT change A1–A4, C1–C37, or any resolved U decision. It only
schedules deferred items (U4, U6, U8, U10) and new frontend work. Human approval
was given before Phases 1 and 2 implementation began.

---

## Phase 3 — roadmap (from 2026-11-30)

**Status: in progress — Sprint 14 (D25) and Sprint 15 (D26) implemented 2026-11-30;
Sprints 16–17 planned.** These are infrastructure and verification sprints. They do
**not** change A1–A4, C1–C37 or U1–U14. Where a choice is still an open human
decision (U10 real provider, U8 chargebacks/reversals, deployment target, notification
delivery), the sprint is **gated** and no answer is assumed or invented. Implementation
mechanisms introduced in these sprints get recorded as **derived decisions (D25+)** —
never as new approved business rules.

Suggested order: **14 → 15 → 16 → 17**. Validate the seat-claim invariant under
load *before* real money is involved.

### Sprint 14 — Reproducible local stack (Docker + config hygiene) — 4h

**Status: implemented 2026-11-30 — container run not yet verified (Docker CLI is not
installed on this machine).** No human business-rule decision blocked this sprint.

- **Goal:** one command brings up the whole app without LocalDB; no secrets in
  tracked files; the local stack resembles production constraints.
- **Files/modules (delivered):**
  - `docker-compose.yml` — `sqlserver` (SQL Server 2022 Linux, named `mssql-data`
    volume, `sqlcmd` healthcheck), `api` (built from the repo root, waits for SQL),
    `web` (nginx serving the Vite build, waits for the API).
  - `src/MovieReservationSystem.Api/Dockerfile` — multi-stage `sdk:10.0` →
    `aspnet:10.0`, runs as the non-root `app` user, listens on `8080`.
  - `frontend/Dockerfile` + `frontend/nginx.conf` — `node:22-alpine` build → nginx
    with SPA fallback and `/healthz`.
  - `.env.example` (tracked) + `.env` (ignored) for `MSSQL_SA_PASSWORD`, `JWT_KEY`,
    `TMDB_API_KEY`, `GATEWAY_WEBHOOK_SECRET`, `CORS_ALLOWED_ORIGINS`,
    `VITE_API_BASE_URL`.
  - `src/MovieReservationSystem.Api/Configuration/CorsOptions.cs` + `Program.cs` —
    `Cors:AllowedOrigins` (comma-separated) replaces the hard-coded dev origins,
    with local-dev defaults when unset.
  - `.dockerignore` (root) and `frontend/.dockerignore` keep secrets and build
    outputs out of the images.
  - Frontend `VITE_API_BASE_URL` was already supported by `frontend/src/api/client.ts`.
- **Definition of Done:**
  - ⏳ `docker compose up` — files written; **not run here because Docker is not
    installed**. Run `docker compose up --build` once Docker Desktop is available.
  - ✅ API `/health` healthy locally on 5000 after the change.
  - ✅ CORS: `Cors__AllowedOrigins=http://localhost:9999` returned
    `Access-Control-Allow-Origin: http://localhost:9999` on preflight; an unlisted
    origin received no allow header.
  - ✅ `git check-ignore .env` confirms `.env` is ignored; no real secrets in
    tracked files (only dev placeholders in `.env.example` / `appsettings.json`).
  - ✅ LocalDB smoke data untouched (the container uses its own `mssql-data` volume).
  - ✅ `dotnet build` 0 warnings/errors; `dotnet publish` (Release,
    `UseAppHost=false`) succeeds; `npm run build` 0 errors.
- **Mechanisms (D25):** SQL Server 2022 image; migrations + admin seed already run
  at API startup (`Program.cs`), so the container applies them on boot; nginx SPA
  fallback; configuration via `Section__Key` env vars.
- **Out of scope:** cloud deployment, real payments, CI, stress tooling, and
  migrating the LocalDB smoke data into the container volume.

### Sprint 15 — Concurrency & stress test suite — 4–6h

**Status: implemented 2026-11-30 as D26. All five scenarios passed; results in
[`Stress-Test-Report.md`](../testing/Stress-Test-Report.md), process/runbook in
[`Stress-Testing.md`](../testing/Stress-Testing.md).**

- **Goal:** prove A1–A4 (no double-booking, multi-seat atomicity, unique seat
  ownership) and the C26 expiry/payment race before live money is involved.
- **Files/modules (delivered):**
  - `tests/StressHarness/` — .NET 10 console harness (setup + scenarios 1, 2, 4, 5).
  - `tests/stress/run-stress.ps1` — drops/recreates the isolated LocalDB database
    `MovieReservationSystemStress`, builds the API and harness, starts the API on
    port 5055, runs the suite, stops the API.
  - `tests/stress/expired-hold.ps1` — scenario 3 (stale charge + worker expiry).
  - `docs/testing/Stress-Testing.md` (runbook) and `docs/testing/Stress-Test-Report.md` (results).
- **Scenarios and recorded results (50 users, 60-seat hall):**
  1. Same-seat race → **1 success, 49 × `409`, 0 other**; one active reservation.
  2. Overlapping multi-seat pairs → **1 success, 49 × `409`**; winner holds both
     seats, no partial reservation.
  3. Expiry race → stale charge returned `409`, reservation `Expired`, seat released,
     `PendingExpired` attempt recorded; the worker expired an untouched hold in
     **4.74 s**.
  4. Webhook replay → **100/100 `200`**, exactly **1** payment (`Received`).
  5. Browse/seat load → **600 requests, 0 errors**, p50 **10.3 ms**, p95 **26.5 ms**,
     ~**1,227 req/s** on this machine (not a capacity benchmark).
- **Definition of Done:** scripts committed and runnable against an isolated LocalDB
  database (the Docker-stack run is still pending Sprint 14's Docker install); zero
  double-bookings and zero partial reservations reported; results recorded in
  `docs/testing/Stress-Test-Report.md`.
- **Gate:** the numeric pass thresholds and the tool choice are **proposed acceptance
  criteria** — used for this run but not adopted as existing requirements. Confirm or
  change them as human acceptance criteria.
- **Out of scope:** production load testing, real payment-provider traffic.

### Sprint 16 — Real payment provider (GATED) — 6–8h

**Status: planned but blocked until a human decides U10 and the U8 reversal
policy.** Sprint 14/15 work can proceed independently.

- **Prerequisites (human):** provider choice, sandbox/live credentials, webhook
  URL and secret, and what counts as a chargeback/reversal in reporting.
- **Goal:** replace `SandboxPaymentGateway` with a real adapter behind the
  existing `IPaymentGateway`; verified webhooks, idempotency, reconciliation,
  real refund/chargeback status mapping. Keep offline `/receive` and `/fail` for
  manual receipt cases.
- **Definition of Done:** end-to-end live-mode charge in provider test environment
  moves Pending → Confirmed; duplicate/replayed webhooks are no-ops; a full
  refund updates the original `Payment` (D16) and dispute state (D23); no
  secrets committed.
- **Out of scope:** multi-currency conversion (currency stays per showtime, U14),
  seat tiers, new money rounding rules (D21 stands).

### Sprint 17 — Real deployment (GATED) — 6–8h

**Status: planned but blocked until the deployment target, domain/TLS and budget
are chosen.**

- **Prerequisites (human):** cloud/PaaS vs. VPS, domain name, managed DB vs.
  container DB, secret store, notification delivery mechanism (still unspecified).
- **Goal:** deploy API + web with HTTPS, managed SQL DB with backups, CORS origins
  set to the real domain, env-based secrets, static frontend hosting, health
  checks, logs/metrics/alerts, and a deployment/rollback runbook.
- **Definition of Done:** the app is reachable at the chosen domain, `/health` is
  green, a booking + sandbox payment works end-to-end in the deployed
  environment, and rollback is documented.
- **Out of scope:** auto-scaling policies, CDN edge caching, multi-region.

### Unnumbered work, 2026-11-30 — Integration tests and UI polish

**Status: done 2026-11-30.** Done between Sprint 15 and the gated Sprint 16, so it
does not use a sprint number (Sprint 16 stays "Real payment provider"). Frontend and
test work only, apart from one additive API field (below). No A/C/U decision changes.

- **Integration tests:** `tests/MovieReservationSystem.IntegrationTests` runs 8 API tests
  against a real SQL Server in Docker (double booking, payment webhook idempotency).
  Run with `dotnet test tests/MovieReservationSystem.IntegrationTests` (Docker must be running).
- **UI:** dark cinema theme; seat page rebuilt as a seat map (screen, rows, aisle, taken and
  selected seats) with a booking summary; My Reservations shows a live countdown for the
  10-minute hold.
- **Admin TMDB picker:** poster cards with year and overview; the form sends `tmdbId` so the
  API fills duration and genres (TMDB search results do not include runtime). The search
  endpoint gained an optional `Overview` field in `TmdbCandidate`.
- **Out of scope:** payment provider (Sprint 16), deployment (Sprint 17).

### Approval required

Sprints 14 and 15 need only the normal per-sprint go-ahead. Sprint 16 must not
start until U10/U8 are decided by a human; Sprint 17 must not start until the
deployment target and domain are decided. No A/C/U decision status changes are
proposed here.
