# Movie Reservation System — Agent Rules (Implementation Phase)

## Project overview

Backend system for a movie reservation service. Users sign up/log in, browse movies and
showtimes, reserve seats for a showtime, and manage their reservations. Admins manage
movies/showtimes and produce reporting.
Roadmap source: https://roadmap.sh/projects/movie-reservation-system

## Current phase

**Sprints 1–13 complete and pushed.** Phase 1 backend (Sprints 1–8) and Phase 2
(Sprints 9–13: frontend shell/auth/CORS, movie browsing/booking, admin UI, CSV/date
filters, MiniMax design refresh, gateway adapter + sandbox charge/webhook, dispute
recording, admin seat-map). A1–A4, C1–C37, U1–U14 unchanged; U10 real provider and U8
reversals remain open human decisions.

**Phase 3 in progress:** Sprint 14 (Docker + config hygiene, D25) is implemented but its
container run is pending a Docker Desktop install. Sprint 15 (concurrency/stress suite,
D26) is implemented — runbook in `docs/testing/Stress-Testing.md`, results in
`docs/testing/Stress-Test-Report.md`. Sprints 16–17 remain planned in `docs/planning/Implementation.md` —
real payment provider (gated on U10/U8), cloud deployment (gated on
target/domain/TLS/notification decisions). No business rules or decision statuses are
changed by the plan.

## Rules for AI agents working on this project

- Do NOT implement features, write application source code, initialize the application,
  or install packages — unless explicitly instructed otherwise by a human.
- Always review `docs/requirements/Requirements.md` and `docs/decisions/Decision-Log.md` before proposing changes.
- Ask for explicit human approval before changing approved decisions (A1–A4) or
  confirmed rules (C1–C13).
- Preserve the statuses in `docs/decisions/Decision-Log.md`: confirmed (C1–C13), derived (D1–D9),
  approved (A1–A4), open (U1–U6). Never silently turn an open decision into an
  approved or confirmed one — propose it as a change request instead.
- Report contradictions and gaps (see docs/requirements/Requirements.md) instead of inventing requirements.
