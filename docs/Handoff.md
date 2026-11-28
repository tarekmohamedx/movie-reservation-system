# Handoff — Movie Reservation System

## State

Backend Phase 1. **Sprints 1–3 complete.** Sprint 4 (showtimes + conflict rules) is next.
Planning is closed; `Requirements.md` and `Decision-Log.md` are the source of truth for rules.

## Done

**Planning**
- Requirements + decision log finalised: A1–A4 approved, C1–C37 confirmed, D1–D12 derived,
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
| GET | `/health` | anonymous |
| GET | `/tmdb/movies/{id}` | anonymous (dev/debug only) |

### Verified (2026-11-28, local run against LocalDB)

`dotnet build` → 0 warnings, 0 errors. Smoke test results:

- cinema create → 201; hall `rows=5, seatsPerRow=4` → 20 seats `A1..E4`;
  hall `rowSizes=[8,10,8]` → 26 seats; hall `rows=0` → 400 `"rows must be at least 1."`
- movie by TMDB id 550 → title/runtime/poster/genres pulled; availability window stored.
- movie without availability → 400; inverted window → 400; admin override (title/duration/
  genres) beats TMDB values.
- soft delete → 204, then `GET /movies/{id}` → 404 and the movie leaves the list.
- regular user creating a cinema → 403; duplicate genre → 409.

## Decisions captured during implementation

- Stack: .NET 10 + SQL Server (EF Core, LocalDB for dev).
- Ticket price + currency on **Showtime** (`Showtime.Price`, `Showtime.Currency`), not Movie — U14.
- TMDB API key lives in the `Tmdb__ApiKey` environment variable, never in the repo.
- Notifications: outbox table + SMTP (Sprint 7).
- Availability windows are mandatory on movie create/edit (C17).

## Known issues / open items

1. **C21 auto-shift is not implemented yet** (planned for Sprint 7). Until then, editing a
   movie's duration does not move existing showtimes. Sprint 4 introduces showtimes, so
   between Sprint 4 and Sprint 7 this is a real gap — do not forget it.
2. **U5 (block movie/showtime edits when active bookings exist)** is not implemented;
   planned with Sprint 7 cancellation work.
3. Deferred by decision: U4 money rounding (design), U8 refund/dispute edge cases and
   U10 payment gateway (implementation).
4. `docs/Test_scenarios.md` still covers Sprint 1 only; Sprint 3 was verified by the smoke
   test above, not by a written scenario list.
5. Dev LocalDB now contains smoke-test data: cinema `Cairo Festival City`, halls
   `Hall 1` (5×4) and `Hall 2` (8,10,8), movies `Fight Club` and a soft-deleted
   `Fight Club (Director Cut)`, genre `IMAX Only`, plus a throwaway `user#####` account.
   Delete or reuse it as you like.
6. The TMDB key was pasted in chat once — rotate it at themoviedb.org if that transcript is shared.

## Next

**Sprint 4 — showtimes + conflict rules (C17, C18, C20, D10)**
- `ShowtimeController` + `ShowtimeService`: create showtime (movie + hall + start + price + currency).
- Reject conflicts in the same hall: same start, overlapping duration, missing breaks;
  next showtime ≥ previous start + duration + 10 min + 15 min (D10).
- Reject starts outside the movie's availability window for that cinema (C17).
- Out of scope: duration-change auto-shift (C21, Sprint 7).
