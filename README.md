# Movie Reservation System

Full-stack movie reservation app, built from the [roadmap.sh project brief](https://roadmap.sh/projects/movie-reservation-system). Users browse movies and showtimes, reserve seats, pay, and manage their reservations; admins manage movies, genres, cinemas, halls, showtimes, and reservations, and view reports.

## Live demo

**[Open the app](https://theaterseat-demo.pages.dev)**

Create a customer account, pick a showtime and seats, then pay in hosted Stripe Checkout.
Payments are **test mode only**, no real money. Use card `4242 4242 4242 4242`, any future
expiry date and any 3-digit CVC. A successful signed Stripe webhook confirms the booking.
Use `4000 0000 0000 0002` to try a declined payment. After a decline, seats stay held for
the rest of the original 10-minute window so another test card can be tried.

The demo backend runs on MonsterASP.NET with SQL Server; the React frontend is on
Cloudflare Pages. Free hosting may need a moment to wake up. Demo data may be reset.
Do not enter real card details or reuse an important password. Payments stay in test mode:
refunds are real Stripe test-mode refunds, but no money moves.

## Stack

- **Backend:** ASP.NET Core 10, C#, EF Core 10, SQL Server
- **Frontend:** React 19, TypeScript, Vite (admin + booking UI)
- **Auth:** JWT with role claims (user / admin)
- **Infra:** Docker Compose (SQL Server + API + nginx), background hosted services
- **External:** Stripe Checkout (test mode), TMDB API (movie metadata), SMTP (email notifications)

## Highlights

- **No double booking, enforced in the database.** A filtered unique index on `(SeatId, ShowtimeId) WHERE ReleasedAt IS NULL` makes seat ownership unique per showtime, so correctness does not depend on application code alone. Multi-seat bookings are all-or-nothing inside one transaction.
- **Verified under contention.** A custom stress harness races 50 users against the same seat: exactly one winner, zero double bookings, zero partial reservations, and 100/100 duplicate payment webhooks handled idempotently. Numbers and runbook: [docs/testing/Stress-Test-Report.md](docs/testing/Stress-Test-Report.md).
- **10-minute seat holds.** Seats are held as `Pending` at checkout; a background worker expires unpaid holds and releases the seats.
- **Stripe Checkout in test mode.** Server-priced hosted checkout, signature/amount/currency validation, idempotent webhook confirmation. Live keys and live-mode events are rejected. The original sandbox gateway remains available as a configurable fallback.
- **Refunds that actually happen.** A cancellation or an expired paid hold records a durable refund request in the same transaction as the state change. A background worker leases the request, calls Stripe with a per-intent idempotency key, polls the provider refund, and only marks the payment refunded when Stripe reports `succeeded`. Provider failures stay visible on the admin payments screen for review instead of being reported as refunded.
- **Serialized booking writes.** Every writer that can change seat state (reservation create, cancel, payment webhook, hold expiry, showtime cancel/create, movie duration edits) takes the same SQL application lock inside its transaction, so a cancellation cannot interleave with a payment confirmation. The lock is deliberately coarse: correctness over throughput for a demo.
- **Rate limiting and password policy.** Login and signup are limited per IP, booking per user, with at most three active holds per user. New passwords must be 12-128 characters and are stored as versioned PBKDF2-SHA256 (600k iterations); older hashes upgrade on the next successful login.
- **UTC time contract.** API timestamps are UTC with `Z` on the way out and require an offset on the way in; day filters and admin reports use Cairo day boundaries and the UI displays Cairo time.
- **Continuous integration.** GitHub Actions builds the solution, runs the unit tests, runs the integration tests against a real SQL Server container, scans NuGet and npm for known vulnerabilities, and builds and lints the frontend.
- **Outbox notifications.** Reschedule/cancellation emails are queued in an outbox table inside the causing transaction and drained by a background delivery worker via SMTP.
- **Showtime scheduling rules.** Conflict detection per hall with mandatory breaks (10 min internal + 15 min post-show), availability windows per cinema, and automatic rescheduling of future showtimes when a movie's duration changes.
- **Admin reporting.** Seats reserved/available, revenue (locked-in booking prices), and failed booking attempts with reasons.

## Solution layout

```
src/
  MovieReservationSystem.Api/            # Controllers, JWT auth, hosted workers, config
  MovieReservationSystem.Core/           # Entities + pure business-rule services
  MovieReservationSystem.Infrastructure/ # EF Core, migrations, TMDB, email, payments, seed
frontend/                                # React + Vite SPA
tests/
  MovieReservationSystem.Core.Tests/     # xUnit tests for the business rules
  MovieReservationSystem.IntegrationTests/ # API + real SQL Server (Docker): double booking, payment webhook
  StressHarness/ + stress/               # Concurrency stress suite
docs/                                    # requirements/, decisions/, planning/, testing/, security/, design/
```

## Run it

### With Docker (everything at once)

```bash
cp .env.example .env   # fill in the values
docker compose up --build
```

- API: http://localhost:5000 (Swagger UI with JWT authorize button)
- Frontend: http://localhost:8080
- Seeded admin: `admin` / `admin` (dev only)

### Locally (no Docker)

```bash
cd src/MovieReservationSystem.Api
dotnet ef database update   # applies migrations to LocalDB
dotnet run
```

Then `cd frontend && npm install && npm run dev`.

Required configuration (see [.env.example](.env.example)): SQL Server password, JWT key, webhook secret. Optional: TMDB API key, SMTP settings (without SMTP, notifications stay Pending in the outbox for inspection).

### Public demo (free hosting)

The API + SQL Server can run on MonsterASP.NET's free plan with the frontend on Cloudflare Pages.
Step by step, env vars and limitations: [docs/deployment/Deploy-MonsterASP.md](docs/deployment/Deploy-MonsterASP.md).
Demo data script: `scripts/seed-demo.mjs`. Note: on the free plan the site sleeps when idle, so
the first request can be slow. The live demo now uses Stripe Checkout in test mode.
Current rollout details and safety limits: [Stripe demo deployment](docs/deployment/Stripe-Demo.md).

## Tests

```bash
dotnet test tests/MovieReservationSystem.Core.Tests          # unit tests for the Core business rules
dotnet test tests/MovieReservationSystem.IntegrationTests    # integration tests (needs Docker running: Testcontainers starts SQL Server)
powershell tests/stress/run-stress.ps1       # full concurrency suite (see docs/testing/Stress-Testing.md)
```

The integration suite covers the old double-booking and webhook cases plus the audit fixes against a
real SQL Server: a cancellation racing a paid webhook always leaves a refund request, an admin showtime
cancel queues a provider refund and the worker completes it, a booking cannot survive a concurrent showtime
cancel, signup rejects short passwords while login is rate limited, and a fourth active hold is rejected
while a cancellation frees quota. The same suite runs on every push and pull request in GitHub Actions
([.github/workflows/verify.yml](.github/workflows/verify.yml)).

## Main API surface

| Area | Endpoints |
|------|-----------|
| Auth | `POST /account/signup`, `POST /account/login`, `POST /users/{id}/promote` |
| Browse | `GET /movies?date=YYYY-MM-DD`, `GET /showtimes/{id}/seats` |
| Reservations | `POST /reservations`, `GET /reservations`, `GET /reservations/{id}`, `DELETE /reservations/{id}` |
| Payments | `POST /payments/{reservationId}/checkout`, `POST /payments/stripe/webhook`, `POST /payments/{reservationId}/receive`, `POST /payments/{reservationId}/fail`, `POST /payments/gateway/webhook` |
| Admin | CRUD for movies, genres, cinemas, halls, showtimes + `POST /showtimes/{id}/cancel`, `GET /reports/...` |

## Project docs

- [Requirements.md](docs/requirements/Requirements.md) — product scope and rules
- [Decision-Log.md](docs/decisions/Decision-Log.md) — approved/confirmed/derived design decisions with reasons
- [docs/security/Security_issues.md](docs/security/Security_issues.md) — risk register and dependency CVE audit
- [docs/testing/Stress-Testing.md](docs/testing/Stress-Testing.md) + [docs/testing/Stress-Test-Report.md](docs/testing/Stress-Test-Report.md) — concurrency verification
- [docs/testing/Audit-Remediation.md](docs/testing/Audit-Remediation.md) — what the December 2026 audit found and how each finding was fixed, with remaining limits
- [docs/planning/Implementation.md](docs/planning/Implementation.md) — sprint plan and implementation history

## Notes

This project was built with AI-assisted development workflows (see AGENTS.md). All design decisions, trade-offs, and verification results are documented in the decision log and stress reports linked above.
