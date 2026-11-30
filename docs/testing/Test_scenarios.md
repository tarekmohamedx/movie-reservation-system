# Test Scenarios — Movie Reservation System (Sprint 1 scope)

## Sprint 1 — Data model, migrations, seed admin, TMDB client

1. **Migrations:** `dotnet ef database update` → schema contains Cinemas, Halls, Seats, Movies, Genres, MoviesGenres, Showtimes, Reservations, ReservationSeats, Payments, NotificationOutboxes.
2. **Seed (C13):** Fresh DB → admin user exists; password verifies (dev creds); admin has Role = Admin.
3. **TMDB valid ID:** `GET /admin/movies` (admin token) → Movie returned with TMDB-mapped Title, poster URL (absolute), Duration, ReleaseDate, genres.
4. **TMDB invalid ID:** Not found → 400/404, nothing persisted.
5. **TMDB API failure:** 502 with "external lookup unavailable" message; no partial state.
6. **Hall generation:** `POST /admin/halls {rows: 5, seatsPerRow: 4}` → Hall.SeatCount == 20, names in A1–A5 / B1–B5 / …, per Requirements §Halls.
7. **Hall validation:** `rows: 0` or `seatsPerRow: 0` → 400; max seats sanity check.
8. **Movie add by TMDB id:** 200 with pulled fields (Title, PosterUrl, Duration, ReleaseDate, Genres).
9. **Health:** `GET /health` → 200 (if implemented).

## Security scenarios (Sprint 1)

10. Invalid/expired health/admin routes — no sensitive data leaks without auth (verified during Sprint 2: unprotected admin endpoints — 401).

## Sprint 2–8 notes

Each later sprint adds its own sprint-specific test scenarios and security scenarios.
