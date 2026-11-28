# Review Questions — Sprints 3–5 (Movie Reservation System)

Saved for later practice. Each sprint's questions were added after that sprint.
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

## Sprint 4 — extra questions

**Q8. Conflict rule (C20, D10)**
Two showtimes in the same hall: movie A (139 min) at 20:00 and movie B at 22:30.
Does B conflict? Why or why not? (Hint: block = start + duration + 25.)

**Q9. Availability window (C17)**
A showtime starts at 23:30 on the last day of a movie's availability window,
and the movie runs 140 minutes. Is this allowed? Why?

**Q10. Who can create a showtime?**
Which role, and which endpoint?

---

## Sprint 5 — extra questions

**Q11. All-or-nothing (A1, A4, A3)**
A user selects seats A1 and A2. A2 is already held by someone else.
What happens to A1? Why?

**Q12. Which statuses are "active"? (D12, D13)**
Someone suggests a filtered unique index `WHERE Status IN (1,2)`.
Which statuses are those, and why is that wrong?

**Q13. Cancellation boundary (D7)**
A showtime starts in 25 minutes. The user calls `DELETE /reservations/{id}`.
What status code, and why? What if it starts in 45 minutes?

---

## Sprint 6 — extra questions

**Q14. Payment gate (U3, U10, D14)**
A regular user calls `POST /payments/{reservationId}/receive` with a receipt number.
What status code, and why?

**Q15. Just-missed hold (C25, C26)**
A pending hold expires at 10:00. At 10:01 an admin records a receipt.
What happens to the reservation, and is a payment row created?

**Q16. Failed payment (C26, D6, U13)**
Payment fails. Name the reservation status, what happens to the seats, and what
gets written for the report.

---

## Answers

**Q1.** `400` — `Each cinema can appear only once in the availability list.`
`MovieAvailability` has a composite primary key `(MovieId, CinemaId)`, so one window
per cinema per movie. Workaround: extend the single window to cover both periods.

**Q8.** 20:00 block ends at 20:00 + 139 + 25 = 22:44. B starts at 22:30 < 22:44 → **conflict** (overlapping blocks). B must start at ≥ 22:44.

**Q9.** **Yes, allowed.** C17: only the *start* must be inside the window; the showtime may end after the window closes (example in Requirements.md: 11 PM showtime on the last day is fine even past midnight).

**Q10.** Admin only — `POST /showtimes`. Non-admin → 403.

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

**Q11.** **Nothing is reserved** — A1 is not held. A2 is detected as taken → 409 with
the taken seat IDs (U2); the whole request fails in one transaction (A1/A4). The filtered
unique index also stops a simultaneous race from double-booking (A3).

**Q12.** `1 = Confirmed`, `2 = Cancelled`. Wrong both ways: Cancelled must free the seat
(D6) but would still block it, and `Pending` (0) — an active hold (D12) — would be
**excluded**. The implemented index is `(SeatId, ShowtimeId) WHERE ReleasedAt IS NULL`
(D13), which covers Pending + Confirmed and excludes released rows.

**Q13.** **25 min → 400.** D7: cancellation is allowed only while the start is more than
30 minutes away. **45 min → 204**, status becomes `Cancelled` and the seats are released
(D6). (Booking itself is allowed while strictly future, U1.)

**Q14.** **403 Forbidden.** In phase 1 an Admin records offline receipts (D14, U10);
a user self-confirming would bypass the payment gate (U3). U12 gives admins manage rights.

**Q15.** **409 Conflict**, no payment row. The hold is gone: reservation → `Expired` and
the seats are released (C26/D6). The conditional update means the worker and the receive
endpoint cannot both win.

**Q16.** Reservation → **`Expired`** (never `Released`); seats are freed via `ReleasedAt`
(D6). A `Payment` row with `Status = Failed` plus a `BookingAttempt` with reason
`PaymentFailed` are stored for the C35/U13 report.
