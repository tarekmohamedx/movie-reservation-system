# Review Questions — Sprint 3 (Movie Reservation System)

Saved for later practice (skip now, return before Sprint 4).
Each question is a scenario. Answers are at the bottom — cover them up first.

## Questions

**Q1. Availability windows (C17)**
A movie is available at Cinema A from 1–30 Nov and at Cinema B from 15 Dec – 15 Jan.
The admin then tries to add a *second* window for Cinema A (1–15 Dec).
What happens, and why?

**Q2. Hall seat generation (C14)**
An admin creates a hall with `rows = 5, seatsPerRow = 4`.
How many seats are created and what are the first/last labels?
What happens if they send `rows = 0, seatsPerRow = 4`?

**Q3. TMDB override (C16)**
A movie is added with `tmdbId = 550` and the admin also sends
`title = "Fight Club (Director Cut)", durationMinutes = 141, genres = ["Drama"]`.
Which values win, and what is the rule?

**Q4. Soft delete (C22)**
An admin deletes a movie that has past showtimes.
What does `GET /movies/{id}` return afterwards? Is the row removed from the database?
What about its history?

**Q5. Required availability (C17)**
What does the API return if an admin creates a movie without the `availability` field?

**Q6. Admin vs user (C2, C3, U12)**
A regular (non-admin) user calls `POST /cinemas`. What status code?
Which endpoints from Sprint 3 are public (no token)?

**Q7. Security (S4, S6)**
Where is the TMDB API key stored, and why is it not in the repo?
Which package vulnerabilities were fixed in Sprint 3?

---

## Answers

**Q1.** `400` — `Each cinema can appear only once in the availability list.`
`MovieAvailability` has a composite primary key `(MovieId, CinemaId)`, so one window
per cinema per movie. Workaround: extend the single window to cover both periods.

**Q2.** 20 seats, labels `A1` … `E4`. With `rows = 0` → `400 "rows must be at least 1."`
(Seat generation lives in `HallService.GenerateSeats`; rows are lettered A–Z.)

**Q3.** The admin-supplied values win (C16): title becomes `Fight Club (Director Cut)`,
duration 141 min, genres `["Drama"]`. TMDB is a starting point; admin edits override.

**Q4.** `GET /movies/{id}` → `404`. The row stays (`IsDeleted = true`), and past
showtimes/history remain available (C22).

**Q5.** `400` — `At least one availability window is required.` (C17.)

**Q6.** `403 Forbidden`. Public Sprint 3 endpoints: `GET /cinemas`, `/cinemas/{id}`,
`/cinemas/{cinemaId}/halls`, `/halls/{id}`, `/genres`, `/movies`, `/movies/{id}`.

**Q7.** In the `Tmdb__ApiKey` environment variable (never committed).
Fixed: `Microsoft.OpenApi` 2.0.0 → 2.7.5 (CVE-2026-49451), and
`System.Security.Cryptography.Pkcs` / `.Xml` 9.0.4 / 9.0.0 → 9.0.23
(CVE-2026-84008, CVE-2026-32203 + 8 others). Build is now 0 warnings.
