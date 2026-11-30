# Changelog

What was built and when, taken from git history (`git log`). Sprint scope, files and
acceptance criteria live in [planning/Implementation.md](planning/Implementation.md);
design decisions (A/C/D/U ids) in [decisions/Decision-Log.md](decisions/Decision-Log.md).

## 2026-11-30 — Docs, tests, UI polish

- **Integration tests** (`3f9f040`, merged `0b1556f`): 8 API tests on a real SQL Server in
  Docker covering double booking and payment webhook idempotency
  (`tests/MovieReservationSystem.IntegrationTests`).
- **README and unit tests** (`db5daea`): root README, xUnit tests for the Core business rules
  (`tests/MovieReservationSystem.Core.Tests`).
- **Docs reorganized** (`67d917e`) into `docs/requirements`, `decisions`, `planning`, `testing`,
  `security`, `design`.
- **UI redesign** (`e5b6401`, merged `e720790`): dark cinema theme, visual seat map (screen,
  rows, aisle, taken/selected seats), booking summary panel, live 10-minute hold countdown on
  My Reservations.
- **TMDB picker** (`8ba4605`, merged `ac977f0`): poster cards with year and overview in
  Admin > Movies; picking a result sends `tmdbId` so the API fills runtime and genres; the
  TMDB search endpoint also returns the overview.
- **Phase 3 plan and Docker + stress suite** (`186e066`, `9f284a0`): Sprint 14 (Docker Compose
  stack, D25) and Sprint 15 (concurrency stress suite, D26).

## 2026-11-29

- Sprint 13 (`c7bcb51`): payment gateway adapter, disputes, admin seat map, MiniMax UI refresh.
- Sprint 12 (`a6a3d8d`): money rounding (U4, D21), CSV export, date-range filters.

## 2026-11-28

- Sprint 11 (`bf21a39`): admin UI (genres, cinemas, halls, movies, showtimes, reservations, reports).
- Sprint 10 (`c440ac7`): user booking flow (movies, seats, reservations, cancel) and MiniMax design system.
- Sprint 9 (`261633b`): frontend shell, auth, CORS (Vite, React, TypeScript).
- Phase 2 plan (`c0adde6`).
- Sprint 8 (`5067b40`): admin reports and reservations view.
- Sprint 7 (`0b30968`): cancellations, refunds, auto-reschedule, notifications.
- Sprint 6 (`59340b0`): offline payments and status transitions.
- Sprint 5 (`345202f`): reservation flow with database-level no-double-booking.
- Sprint 4 (`45865fe`): showtimes and conflict rules (10 + 15 minute breaks).
- Sprint 3 (`25d248d`): cinemas, halls, seat generation, movies, genres, availability.
- Sprint 2 (`524a09c`): authentication and authorization.

## 2026-11-21

- Sprint 1 (`3aa768a`): data model, migrations, seed admin, TMDB client.
- Planning and Sprint 1 scope (`76b7567`).
