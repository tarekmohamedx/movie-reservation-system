# Review Questions — Sprints 3–12 (Movie Reservation System)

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

## Sprint 7 — extra questions

**Q17. User cancel of a paid ticket (U8, D16, D7)**
A user cancels a Confirmed reservation 45 minutes before showtime. What is recorded
on the Payment, what status does the reservation get, and what is released?
Would a cancel 25 minutes before showtime behave differently?

**Q18. Admin cancels a showtime (C32, D15, D16, C30)**
An admin cancels a showtime that has two Confirmed reservations. What happens to
the showtime row, the reservations, the seats, the payments, and the outbox?
What happens if the admin tries to cancel a second time, or a user tries to book
that showtime afterwards?

**Q19. Duration change & auto-shift (C21, D10, D17, C17, C33, D18)**
A movie's duration changes from 60 to 150 minutes. It has a 20:00 showtime and a
22:00 showtime in the same hall (availability until 23:59), and the 22:00 one has a
booking. Where does the 22:00 showtime move, and what happens to the booking?
Name two things that would make the whole update fail with 400.

**Q20. Notifications (C36, D19)**
Where are reschedule/cancellation notifications written, and how are they delivered?
The dev environment has no SMTP host configured — what state are the rows in, and
why is that not treated as a delivery failure?

---

## Sprint 8 — extra questions

**Q21. Capacity report (C35, D2, D13)**
A showtime's hall has 26 seats. Two seats are held by a Pending reservation and
one by a Confirmed reservation; a third reservation expired and released its seat.
What does `GET /reports/capacity` show for `reserved` and `available`?

**Q22. Revenue report (D11, C29, C26)**
A Confirmed reservation with 2 seats at a locked price of 100 each is later
cancelled by the user. Does its 200 still appear in `GET /reports/revenue`?
What about a reservation that expired before payment?

**Q23. Failed attempts report (C35, U13, D14)**
Name the failure reasons that end up in `GET /reports/failed-booking-attempts`, and
which of them come from a Sprint 6 payment flow vs a Sprint 5 booking flow.

**Q24. Admin access (C2, C11, U12)**
A regular user calls `GET /reports/capacity` and `GET /admin/reservations`. What
status code, and why? Which report endpoint would an admin use to see every
reservation across all users?

---

## Sprint 9 — extra questions (frontend)

**Q25. Auth + CORS (Sprint 9)**
The React app runs on `http://localhost:5173` and the API on `http://localhost:5000`.
Why does the API need a CORS policy, and what origin must be allowed for the
browser to let the frontend call `POST /account/login`?

**Q26. Token storage (Sprint 9)**
Where is the JWT kept on the client, how is it attached to API requests, and what
happens to stored auth state when a request returns 401?

**Q27. Route guards (Sprint 9)**
A logged-in non-admin visits `/admin`. What happens? What happens when an
unauthenticated user visits `/reservations`?

---

## Sprint 10 — extra questions (booking flow)

**Q28. Movies by date (C8, Sprint 10)**
`GET /movies?date=2026-11-30` returns only movies that have a showtime on that
date, and each movie includes its showtimes for that day. What does the frontend
MoviesPage use this for?

**Q29. Seat selection (C9, C12, U2, Sprint 10)**
A user selects 2 seats and one is taken by someone else mid-request. What status
code comes back, and what does the UI do with the response?

**Q30. Cancellation (C10, D7, Sprint 10)**
In "My reservations", the Cancel button appears for Pending and Confirmed
reservations. What happens if a user tries to cancel 25 minutes before showtime?

---

## Sprint 11 — extra questions (admin UI)

**Q31. Admin routing (Sprint 11)**
How does the frontend ensure only admins can reach `/admin/*` routes, and what
happens to a non-admin who tries?

**Q32. Reports (C35, D11, Sprint 11)**
Which three reports are shown on the admin Reports page, and what does the revenue
report exclude?

**Q33. Showtime cancel (C32, Sprint 11)**
On the admin Showtimes page, what happens when you click "Cancel" on an active
showtime, and how is the cancelled state shown in the table?

---

## Sprint 12 — extra questions (money + reports)

**Q34. U4 rounding (D21, Sprint 12)**
What is the money rounding policy, to how many decimals, and in which direction?

**Q35. CSV export (Sprint 12)**
How do you get a CSV of the capacity report, and what Content-Type does the API
return?

**Q36. Date-range filters (Sprint 12)**
Which three reports support `from`/`to` date-range filters, and what happens when
both are omitted?

---

## Sprint 13 — extra questions (payments, disputes, seat map, design)

**Q37. Gateway adapter (D22, Sprint 13)**
Which endpoint lets a user pay for a Pending reservation, and which provider runs
locally? Has U10 been settled?

**Q38. Payment failure (C26, D22)**
A sandbox charge is declined (idempotency key starts with `fail`). What happens to
the reservation, the seats and the booking-attempt log?

**Q39. Disputes (D23, Sprint 13)**
Can a payment be disputed twice, and what does "resolve with refund" actually do?
Does this move money externally?

**Q40. Design system & seat map (D24, Sprint 13)**
Which typography scale is used for page titles, and what are the three occupancy
states in the admin seat map? Are brand colors used on ordinary buttons?

---

## Sprint 14 — extra questions (Docker + config)

**Q41. One-command stack (D25, Sprint 14)**
Which services does `docker compose up` start, and on which host ports are the API
and the web app exposed?

**Q42. Secrets (D25, Sprint 14)**
Where do the JWT key, SQL password and gateway webhook secret come from in the
Docker stack, and is `.env` committed?

**Q43. CORS config (D25, Sprint 14)**
How do you allow a new browser origin, and what happens if `Cors:AllowedOrigins`
is not set?

---

## Sprint 15 — extra questions (stress + concurrency)

**Q44. Stress isolation (D26, Sprint 15)**
Which database does the stress suite use, and how is the normal smoke database
protected?

**Q45. Same-seat race (A2/A3, D26, Sprint 15)**
When 50 users book the same seat at the same instant, what should the result counts
be, and what mechanism decides the winner?

**Q46. Expiry race (C26, D26, Sprint 15)**
What happens when a charge arrives after the 10-minute hold expired, and how quickly
does the background worker expire an untouched hold?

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

**Q17.** 45 min → **204**: reservation → `Cancelled` (2), seats released (D6), and the
original `Payment` is marked `IsRefunded=true` with the full `RefundedAmount` and a
reason (D16 — phase-1 offline refund, no external money movement). 25 min → **400**
`"Cancellation is only allowed until 30 minutes before showtime."` (D7) — no changes:
status, Payment and seats stay as they were.

**Q18.** The showtime is **soft-cancelled** (`IsCancelled=true`, `CancelledAt` set), not
deleted (D15). Both reservations → `ShowtimeCancelled` (4), their seats are released,
and each Confirmed payment is refunded (D16). One `UserShowtimeCancelled` outbox row is
queued per affected user (C36/D19). A second cancel → **409**; a later booking attempt →
**400** because cancelled showtimes cannot be booked.

**Q19.** The 22:00 showtime moves to **20:00 + 150 + 25 = 22:55** (D10 block of the
earlier showtime, using its own duration). The booking stays attached to the same
showtime Id and is still `Pending` (C33/D17); admin + user notices are queued (C36).
The whole `PUT /movies/{id}` fails with **400** if (a) the shifted start would exceed
the movie's `AvailableUntil` at that cinema (C17/D17), or (b) there are active bookings
and the request is *not* a duration change — then U5/D18 blocks the edit/delete. In
case (a) the stored duration is unchanged (atomic rejection).

**Q20.** Messages are written to `NotificationOutboxes` inside the causing transaction
by `NotificationOutboxService` (recipient/subject/body + JSON context), then
`NotificationDeliveryWorker` drains them via `EmailSender` (SMTP), marking rows
`Sent`/`Failed` with attempt counts (D19). With no SMTP host configured in dev the
worker does not attempt delivery, so rows stay `Pending` — that is "not attempted",
not a failed send, and lets smoke tests inspect them.

**Q21.** **reserved = 3, available = 23.** Capacity counts active holds only: the expired
reservation's seat was released (`ReleasedAt` set, D6/D13), so it no longer counts.
Pending + Confirmed seats (ReleasedAt IS NULL) = 3. Total 26 - 3 = 23 available.

**Q22.** **No** — once the user cancels, the reservation becomes `Cancelled` (not
`Confirmed`), so its seats drop out of the revenue sum (D11). An expired-before-payment
reservation was never Confirmed, so it never contributed. Revenue only counts seats on
reservations still in `Confirmed` status.

**Q23.** `AlreadyTaken` (Sprint 5 booking flow — a race/seat clash logged in
`ReservationController`), plus `Unavailable`, `ShowtimeClosed` (booking flow),
`PaymentFailed` and `PendingExpired` (Sprint 6 payment flow — `PaymentController` /
expiry worker). All five `BookingFailureReason` values can appear (U13 keeps
`already_taken` as a metric).

**Q24.** **403 Forbidden** on both — C2/C11 make reporting and the all-reservations view
admin-only (U12: users book; admins view/manage). An admin uses `GET /admin/reservations`
to see every reservation across all users (filterable by status, user, showtime, movie,
date).

**Q25.** Browsers block cross-origin requests unless the server opts in via CORS. The API
must allow the frontend origin `http://localhost:5173` (policy "Frontend", added in
`Program.cs`); the preflight `OPTIONS` returns 204 with `Access-Control-Allow-Origin`.

**Q26.** The JWT is stored in `localStorage` under `token` (user under `user`). The axios
client attaches `Authorization: Bearer <token>` on every request. On a 401 response the
interceptor clears both keys and redirects to `/login`.

**Q27.** `/admin` is wrapped in `ProtectedRoute adminOnly`: a non-admin is redirected to
`/`. `/reservations` is wrapped in `ProtectedRoute`: an unauthenticated user is
redirected to `/login` (with the original location saved for post-login return).

**Q28.** It populates the movie grid for the chosen date: each movie card shows its
title, duration, genres, and a row of showtime chips (time · hall · price) that
navigate to the seat-selection page, passing price/currency via router state.

**Q29.** **409 Conflict** with `takenSeatIds`/`takenSeats`. The UI shows an error listing
the taken seats, refreshes the seat grid, and clears the selection so the user can
re-pick.

**Q30.** The API returns **400** "Cancellation is only allowed until 30 minutes before
showtime." (D7) and the reservation is unchanged; the UI surfaces the error message.

**Q31.** `ProtectedRoute adminOnly` checks `isAdmin` from AuthContext (role === 'Admin');
a non-admin is redirected to `/`. The `/admin/*` route renders `AdminLayout` with
nested routes for dashboard, genres, cinemas, halls, movies, showtimes, reservations,
reports.

**Q32.** Capacity (reserved/available per showtime), Revenue (D11 sum of locked prices
of Confirmed reservations, grouped by currency/showtime), and Failed booking attempts
(U13, all `BookingFailureReason` values). Revenue excludes Cancelled, Expired and
ShowtimeCancelled reservations.

**Q33.** It calls `POST /showtimes/{id}/cancel`, which soft-cancels the showtime and
marks affected reservations `ShowtimeCancelled`. The table shows a "Cancelled" badge
and hides the Cancel button for that row (Delete remains).

**Q34.** Half-up to **2 decimal places**; all money stored as `decimal(18,2)`. Rounding
applies on entry (admin price) and at lock time (`PriceLocked`); currency is a
3-letter code per showtime (U14). No fractional units below 2 decimals are
persisted (D21).

**Q35.** `GET /reports/capacity?format=csv` (also revenue and failed-booking-attempts).
The API returns `Content-Type: text/csv; charset=utf-8` with a header row and one
row per record; the frontend "Download CSV" button triggers a browser download.

**Q36.** Capacity, revenue and failed-booking-attempts all support `from`/`to`. When both
are omitted, the full (unfiltered) dataset is returned.

**Q37.** `POST /payments/{reservationId}/charge` (owner or admin) calls
`IPaymentGateway.ChargeAsync`. Locally the derived `SandboxPaymentGateway` runs; it
always succeeds unless the idempotency key starts with `fail`. U10 is **not** settled —
choosing a real provider is still a human decision. `POST /payments/gateway/webhook`
accepts asynchronous gateway events with a shared-secret header (D22).

**Q38.** Payment failure is the C26 failure path: the reservation is conditionally
moved Pending → **Expired** (no `Released` status), active `ReservationSeat` rows get
`ReleasedAt` so the seats are bookable again, a `Failed` `Payment` is recorded, and a
`BookingAttempt(PaymentFailed)` is logged for C35 reporting. A charge on a stale hold
is rejected with 409 because `ExpiresAt <= now`.

**Q39.** No — a dispute can only be opened once on a received, unrefunded payment
(409 otherwise). "Resolve with refund" applies the D16 full refund to the **original**
payment (`IsRefunded`, `RefundedAmount = Amount`, `RefundedAt`, `RefundReason`) and sets
`DisputeStatus = Resolved`. No external money movement occurs; chargebacks/reversals
remain open (D23).

**Q40.** Page titles use `{typography.heading-lg}` (40px / 600 / -1px) via `PageHeader`;
the landing hero uses `{typography.hero-display}` (80px). The admin seat map shows
**Available**, **Held** (Pending) and **Booked** (Confirmed), derived from existing
tables with no schema change (D24). Brand colors are confined to identity moments
(e.g., the `NEW`-style dot/badge) — ordinary buttons stay black/outline/tertiary pills.

**Q41.** Three services: `sqlserver` (SQL Server 2022, host `1433`), `api` (host
`5000` → container `8080`) and `web` (host `8080` → container `80`). The API and web
wait on `depends_on` + healthchecks; the DB uses the named `mssql-data` volume.

**Q42.** From environment variables (`Section__Key` convention) supplied by `.env`,
which is git-ignored; only `.env.example` with placeholders is tracked. Compose maps
them to `Jwt__Key`, `MSSQL_SA_PASSWORD` (inside the connection string) and
`PaymentGateway__WebhookSecret`. No real secrets are committed.

**Q43.** Set `Cors:AllowedOrigins` / `Cors__AllowedOrigins` to a comma-separated list
(e.g. `http://localhost:8080,https://app.example.com`). When unset, the API falls back
to local dev origins (`localhost:5173`, `127.0.0.1:5173`, `localhost:4173`,
`localhost:8080`). Origins not on the list receive no `Access-Control-Allow-Origin`.

**Q44.** The suite uses a separate LocalDB database,
`MovieReservationSystemStress`, and starts the API on port `5055`. The runner drops
and recreates that database by default (unless `-KeepDatabase`), so the normal
`MovieReservationSystem` smoke data is never opened or modified. See
`docs/testing/Stress-Testing.md`.

**Q45.** Exactly **1 success**, **49 × `409`**, and **0 other** statuses, with one
active reservation left. The filtered unique index
`IX_ReservationSeats_ActiveSeatPerShowtime` is the final arbiter (A3); the controller
catches the duplicate-key violation and returns `409` with `takenSeatIds` /
`takenSeats`. The recorded run matched exactly: 1 / 49 / 0.

**Q46.** A stale charge returns **`409`** with “The 10-minute hold expired; seats were
released.” The reservation becomes **`Expired`**, its `ReservationSeat` rows get
`ReleasedAt`, and a `BookingAttempt(PendingExpired)` row is recorded — no payment is
confirmed. The `PendingExpiryWorker` polls every 5 seconds; in the recorded run it
expired an untouched hold in **4.74 s**. See `docs/testing/Stress-Test-Report.md`.
