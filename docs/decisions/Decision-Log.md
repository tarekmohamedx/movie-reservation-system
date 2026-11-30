# Decision Log — Movie Reservation System

**Status: Implementation (Sprints 1–15 complete; Phase 3 in progress).** Version 7 —
records human answers for point 4 (U1–U14), the D3 model shape, derived implementation
decisions (D1–D26), and remaining small open details. Human-approved decisions
(A1–A4) and confirmed rules (C1–C37) are unchanged.

## Approved decisions (human-approved — do NOT change without new approval)

| ID | Decision | Reason | Related feature |
|----|----------|--------|-----------------|
| A1 | Multi-seat booking is all-or-nothing: a booking succeeds or fails as a whole; partial success is not allowed. | Human decision — simplifies UX and reporting; complements the no-double-booking invariant. | Reservation management |
| A2 | A seat cannot have multiple active reservations for the same showtime (seat ownership is unique per showtime). | Human decision — direct strengthening of the no-double-booking rule. | Seat reservation |
| A3 | Database-level integrity constraints must enforce the no-double-booking rule (e.g., unique index on seat rows; conditional unique index on reservations where status is active). | Human decision — the invariant must hold at the DB layer so correctness is independent of application logic. | Seat reservation, Scheduling |
| A4 | Transactions must preserve atomicity for multi-seat bookings — all seat claims + the reservation creation happen in one transaction. | Human decision — guarantees A1 + A2 + A3 together under concurrency; a rollback must free nothing and confirm nothing. | Reservation management, Seat reservation |

## Confirmed rules (C1–C13 from the roadmap, updated per PDF + new PDF rules)

| ID | Rule | Related feature |
|----|------|-----------------|
| C1 | Users can sign up and log in. | Authentication |
| C2 | Two roles: regular user and admin. Admin can manage movies, genres, cinemas, halls, showtimes, and reservations; view reports; promote users to admin. | Authentication / Authorization |
| C3 | Only admins can promote other users to admin. | Authorization |
| C4 | Admins can add, update, and delete movies; manage genres, cinemas, halls, showtimes, and reservations. | Movie management |
| C5 | Each movie has a title, description, and poster image. | Movie management |
| C6 | Movies are categorized by genre. | Movie management |
| C7 | Movies have showtimes. | Scheduling |
| C8 | Users fetch movies and their showtimes for a specific date. | Reservation management |
| C9 | Users can reserve seats for a showtime; see available seats and select them. | Reservation management |
| C10 | Users see their reservations and cancel them — only upcoming ones. | Reservation management |
| C11 | Admins see all reservations, capacity, and revenue. | Reporting |
| C12 | A showtime has a finite seat capacity; overbooking must be avoided. | Scheduling / Seat reservation |
| C13 | Initial admin is created via seed data. | Deployment |
| C14 | Cinema is a branch or location; cinema contains multiple halls; each hall has its own seat layout/capacity. Seats belong to a specific hall. | Cinema structure |
| C15 | Movie attributes: title, description, poster, duration, genres (many-to-many), release date or other external info. | Movies |
| C16 | External movie API: admin provides movie ID or name when adding; system pulls data from external API (e.g., TMDB) and stores locally; admin edits override external data. | Movies |
| C17 | Admin sets "available from"/"available until" per movie at their cinema; a showtime only needs to start within that window (can end after the window). | Movie availability |
| C18 | Showtime = movie + hall + start time; conflicts checked within the same hall only. | Showtime management |
| C19 | After movie end: fixed 10-minute internal break + 15-minute post-show break; next showtime in the hall cannot start before previous showtime + duration + breaks. | Showtime scheduling |
| C20 | New showtime rejected if conflicting with existing one in same hall (same start, overlapping duration, missing breaks). | Showtime conflicts |
| C21 | Changing movie duration: system auto-shifts affected later showtimes; admin notified; reservations follow to new time; users notified. | Automatic showtime rescheduling |
| C22 | Deleted movie remains as historical record; past showtimes/history stay available. | Movie deletion |
| C23 | Reservation flow: User → Movie → Cinema → Hall → Showtime → Seats → Payment → Confirmed. | Reservation flow |
| C24 | Seat availability per showtime; same physical seat can be re-booked for different showtimes in the same hall. | Seat availability |
| C25 | Pending hold: seats held as pending for 10 minutes at checkout; no double-booking while pending; released on timeout. | Pending reservation |
| C26 | Payment: success → Confirmed; failure or timeout → **Expired** (per user decision — `Released` status not introduced). Expired reservations release their associated seats back to availability. | Payment |
| C27 | Multiple seats: each seat becomes its own individual ticket/reservation; tickets bought together share a group or booking ID. | Multiple seats |
| C28 | Confirmed ticket stores user, movie, cinema, hall, showtime, seat, price, status. | Reservation info |
| C29 | Ticket price: uniform per showtime (admin sets showtime price); locked in at booking moment; admin raising later affects only new bookings. | Ticket price |
| C30 | Reservation statuses: Pending, Confirmed, Cancelled, Expired, Showtime cancelled. | Reservation status |
| C31 | Users can cancel per the cancellation policy; the cancellation window (30 min before showtime start) is recorded below (U7). | User cancellation |
| C32 | Admin showtime cancellation: all affected reservations notified; user chooses cancel-and-rebook-different or book-another; refund handling recorded below. | Admin cancellation |
| C33 | Rescheduling: moved showtimes keep reservations valid at new time; user chooses keep or cancel-and-rebook. | Rescheduling |
| C34 | My reservations: users see all reservations with statuses; ticket details viewable. | User reservations |
| C35 | Admin reporting: seats reserved/available, revenue, failed booking attempts (user, showtime, seats, time, reason). | Reporting |
| C36 | Notifications: users on reschedule/cancellation; admins on auto-reschedule. | Notifications |
| C37 | Admin flows: manage movies → genres → cinemas → halls → showtimes → reservations → reports; duration-change shift flow. | Admin flows |

## Derived rules (inferred from required functionality + approved decisions)

| ID | Rule | Status | Reason | Related feature |
|----|------|--------|--------|-----------------|
| D1 | A seat cannot be reserved to more than one reservation at a time. | Approved (via A2) | Superseded by the active-reservation variant of A2; historical wording. | Seat reservation |
| D2 | A showtime's capacity = total number of seats in that showtime. | Confirmed | Capacity is a function of seat generation, not a stored number. | Reporting |
| D3 | One Reservation belongs to exactly one user and can contain one or more seats through ReservationSeat records. | Derived | Seat is the booking unit (A1); corrected per user instruction. | Reservation management |
| D4 | Seats are tied to exactly one showtime. | Derived | Movie → showtime → seat chain; seat selection is per showtime. | Data model |
| D5 | Booking is all-or-nothing for multi-seat reservations. | Approved (via A1) | Direct approval of A1. | Reservation management |
| D6 | Cancelled seats are released back to availability for other users; Expired reservations release their associated seats back to availability (C26). | Derived | Cancellation and expiry release seats. | Reservation management |
| D7 | Cancellation window (approved via U7): users can cancel while the showtime starts **more than 30 minutes in the future**; cancellation is rejected during the final 30 minutes before start and after showtime starts. Booking window (U1): booking allowed while showtime is strictly future (`starts_at > now`). | Approved (via U7) | User cancellation policy decided by human. | Reservation management |
| D8 | Showtimes exist for a movie across the queried date. | Derived | C8: users fetch movies + showtimes "for a specific date". | Scheduling |
| D9 | Users can see seat-level availability per showtime. | Derived | C9: "see the available seats". | Seat reservation |
| D10 | A hall's next showtime starts no earlier than the previous showtime start + movie duration + 10 min + 15 min. | Confirmed | Formalization of C19 scheduling rule. | Showtime scheduling |
| D11 | Revenue = sum of locked-in ticket prices of confirmed reservations. | Confirmed | Grounded in C29 (price locked at booking) + C35 (revenue reporting). | Reporting |
| D12 | While Pending, the seats are active holds — A2/A3 no-double-booking invariants treat Pending and Confirmed as active states. | Confirmed | A2 says "active reservations"; C25 defines pending holds. | Seat reservation |
| D13 | DB-level no-double-booking (Sprint 5 implementation shape): `ReservationSeat` carries a denormalised `ShowtimeId` and nullable `ReleasedAt`; unique filtered index `(SeatId, ShowtimeId) WHERE ReleasedAt IS NULL`. Cancel/Expire sets `ReleasedAt`, freeing the seat for that showtime (D6, C24). `already_taken` attempts are persisted in `BookingAttempts` (U13). | Derived (implementation, 2026-11-28) | A SQL Server filtered index cannot join to `Reservation.Status`; a nullable release mark on the indexed row encodes the active states of D12 without changing A2/A3. | Seat reservation, Reporting |
| D14 | Phase-1 offline receipts (U10) are recorded by an Admin: `POST /payments/{reservationId}/receive` → `Confirmed`, `POST .../fail` → `Expired`. Both use conditional status updates so the expiry worker cannot overwrite a confirmation. `PaymentFailed`/`PendingExpired` are added as `BookingAttempt` reasons for C35/U13. | Derived (implementation, 2026-11-28) | Letting a user self-confirm would bypass the payment gate (U3); U12 gives admins manage/override rights. U10 Phase-2 gateway remains open. | Payment, Reporting |
| D15 | Admin showtime cancellation (C32) is a soft cancel (`Showtime.IsCancelled` / `CancelledAt`), not a delete: affected Pending/Confirmed reservations become `ShowtimeCancelled` (C30), seats are released (D6), confirmed payments are refunded (D16), and one user notification is queued per affected user. Re-booking a cancelled showtime is rejected; a second cancel → 409. | Derived (implementation, 2026-11-28) | C22 keeps deleted movies as historical records; the same principle applies to cancelled showtimes so reservation/payment history survives. No new status beyond C30 is introduced. | Admin cancellation, Reservation status |
| D16 | U8 full refunds are recorded on the original `Payment` (`IsRefunded`, `RefundedAmount`, `RefundedAt`, reason) for user cancellation of a Confirmed ticket and for admin showtime cancellation. Reversals/disputes remain open; no external money movement in phase 1. | Derived (implementation, 2026-11-28) | U8 selects a full refund to the original payment; U10 phase 1 is offline receipts, so the refund is a recorded status change. Reversals/disputes are explicitly deferred (open detail #2). | Refunds, Payment |
| D17 | C21 duration-change auto-shift is the forward-only reschedule path: for each hall used by the movie, later showtimes shift just enough to respect D10 (previous start + own duration + 25 min); reservations follow the showtime by Id (C33); admin + affected users are queued for notification (C36). A shift that moves a showtime outside its C17 availability window rejects the whole update (400). | Derived (implementation, 2026-11-28) | C21 requires auto-shifting affected later showtimes; D10 gives the gap formula; C17 still constrains starts. A rejected plan avoids a partial/inconsistent reschedule. | Auto-reschedule, Notifications |
| D18 | U5 blocks movie edits/deletes when active bookings exist (400), but a duration change is the approved C21/C33 reschedule path and remains allowed — with the D17 availability guard and notifications. Showtime delete already refuses showtimes with reservations. | Derived (implementation, 2026-11-28) | Reconciles U5 ("block changes/deletes with active bookings") with C21/C33 (duration change must shift showtimes and keep reservations valid). Duration change is the one sanctioned exception. | Movie management, Rescheduling |
| D19 | C36 notifications use an outbox + SMTP: `NotificationOutboxService` enqueues recipient/subject/body + JSON context in the causing transaction; `NotificationDeliveryWorker` drains via `EmailSender`, marking rows Sent/Failed with attempt counts. No SMTP host is configured in dev, so rows stay `Pending` for inspection. | Derived (implementation, 2026-11-28) | Outbox pattern keeps notification writes atomic with the business change while delivery happens asynchronously. An unconfigured SMTP host distinguishes "not attempted" from a delivery failure. | Notifications |
| D20 | Sprint 8 reporting aggregates from existing tables without new schema: capacity = hall seat count minus active (ReleasedAt IS NULL) holds; revenue = sum of `PriceLocked` of seats on Confirmed reservations (D11), grouped by currency and showtime; failed attempts = all `BookingAttempt` rows (U13) with reason labels. Admin reservations view reuses `ReservationResponse` shape plus owner identity. | Derived (implementation, 2026-11-28) | C11/C35/D11/U13 require reporting over data already captured in Sprints 5–7; no new entities or migrations are needed. Admin-only endpoints (C2); non-admin → 403. | Reporting |
| D21 | U4 money rounding (Sprint 12): all money is stored as `decimal(18,2)` and rounded half-up to 2 decimal places on entry (admin price) and at lock time (`PriceLocked`). Currency is a 3-letter code stored per showtime (U14). No fractional units below 2 decimals are persisted; revenue sums already-rounded locked prices (D11). | Derived (implementation, 2026-11-29) | U4 was the last open money detail; 2-decimal storage (decimal(18,2)) plus half-up rounding keeps sums exact and avoids floating-point drift. Currency stays per showtime (U14). | Money, Reporting |
| D22 | U10 Sprint 13 gateway adapter: `IPaymentGateway` + `SandboxPaymentGateway`, user `POST /payments/{reservationId}/charge`, `POST /payments/gateway/webhook` with shared secret; a real provider remains a human decision (U10 open detail unchanged). Phase-1 offline `/receive`/`/fail` retained. | Derived (implementation, 2026-11-29) | A deterministic local adapter exercises the charge/webhook flow without resolving the open real-provider choice; conditional status updates keep the expiry worker from overwriting a charge. | Payment, Gateway |
| D23 | U8 Sprint 13 disputes: dispute state is recorded on the original `Payment` (Opened/Resolved, reason, timestamps); a full refund still uses D16 fields with no external money movement; reversals remain open. | Derived (implementation, 2026-11-29) | Disputes extend the existing payment record rather than adding a second money ledger; the adapter refund call is recorded while the offline refund stays a status change. | Refunds, Payment |
| D24 | U6 Sprint 13 admin seat-map: `GET /showtimes/{id}/seat-map` derives occupancy from Seats + active ReservationSeats + Reservation status (Available/Held/Booked); no schema change. | Derived (implementation, 2026-11-29) | U6 can be satisfied from D13's active-hold rows and C30 statuses; an admin-only derived view avoids new tables or duplicated occupancy state. | Seat reservation, Admin flows |
| D25 | Sprint 14 reproducible local stack: `docker-compose.yml` (SQL Server 2022 + API + nginx web) and multi-stage Dockerfiles; config/secrets come from `Section__Key` env vars (`.env` ignored, `.env.example` tracked); `Cors:AllowedOrigins` is a comma-separated allow-list replacing hard-coded dev origins; migrations + admin seed continue to run at API startup. | Derived (implementation, 2026-11-30) | Reproducible environments and no secrets in tracked files; container run pending Docker install. No business rule changed. | Infrastructure, Configuration |
| D26 | Sprint 15 concurrency/stress suite: `tests/StressHarness` (.NET 10 console, 50 concurrent users) + `tests/stress/run-stress.ps1` runner against an isolated LocalDB database `MovieReservationSystemStress` (dropped/recreated per run). Covers same-seat race, overlapping multi-seat race, charge-vs-expiry + worker expiry, 100× webhook replay, and a 600-request browse/seat burst. Numeric pass thresholds are test acceptance criteria, not business rules. | Derived (implementation, 2026-11-30) | Verifies A1–A4 and C26 under real contention without touching smoke data; no schema or business-rule change. Results in `docs/testing/Stress-Test-Report.md`. | Verification, Reservation management, Payments |

## Resolved decisions — human answers recorded

| ID | Decision | Recorded answer | Status |
|----|----------|-----------------|--------|
| U1 | Booking window/upcoming boundary: is booking allowed while showtime is upcoming? What boundary — `starts_at >= now` or `> now`? | Booking allowed while showtime is **strictly future** (`starts_at > now`). Cancellation boundary per D7 remains `starts_at >= now` (boundary nuance — open detail #1). | Resolved |
| U2 | "No seats available" API error contract (HTTP status/message) when booking fails for seat exhaustion. | **HTTP 409 Conflict** with a JSON body listing the taken seat IDs; client can retry or offer alternatives. | Resolved |
| U3 | Payment confirmation gate: the flow between pending and confirmed is payment (PDF §15). Open: whether users can confirm without paying, auto-expiry of unpaid pendings, outcome details. | **Payment required** to reach Confirmed; if no payment within the 10-minute hold (C25), seats release → failure path (Expired, per C26). No confirm-without-payment. | Resolved |
| U4 | Money representation: currency and decimal/rounding rules for ticket price (PDF example: EGP; locale/precision policy not defined). | **Decimal + currency** — price stored as decimal with a currency field on Showtime (`Showtime.Price` decimal(18,2), `Showtime.Currency` 3-letter code). Rounding: half-up to 2 decimals at entry and at lock time; no fractional currency units below 2 decimals (D21). | Resolved |
| U5 | Admin policy for modifying/deleting movies/showtimes with active bookings: block, cascade-cancel, or allow? | **Block changes/deletes with active bookings**; movies soft-deleted (C22); showtime moves via the C33 rescheduling flow. | Resolved |
| U6 | Admin seat-map view: per-showtime seat grid with occupancy — in scope? | **Excluded** — Phase 2; seat availability via capacity (D2). | Resolved |
| U7 | Exact cancellation time limit (PDF §20). | **Approved:** users can cancel until **30 minutes before showtime starts** (grace period = 30 min); cancellation is rejected during the final 30 minutes and after showtime starts. | Resolved (approved) |
| U8 | Refund and payment handling for admin-cancelled showtimes (PDF §21). | **Full refund** of the ticket price to the original payment (offline receipts phase 1; reversal and dispute handling TBD). | Resolved (major), open detail |
| U9 | Final reservation status names (PDF §19). | **Keep C30 names** (Pending, Confirmed, Cancelled, Expired, Showtime cancelled). | Resolved |
| U10 | Payment processing details: gateway, receipts, error reporting, disputes — not defined anywhere. | **Offline receipts in Phase 1** — record payment receipts as received; Phase 2 decides the gateway. | Resolved (major), open detail |
| U11 | Seat count range per booking (min/max; multi-select implied by PDF). | **Any subset of available seats** — max = availability; no additional min/max rules. | Resolved |
| U12 | Admin reservation rights: admins manage reservations (C37), but unclear whether admins can also reserve seats (PDF §12 flow is user-centric). | **View-only** — users book (C9); admins view/manage/override (C37, C32). | Resolved |
| U13 | Scope of failed-booking tracking: PDF excludes tracking attempts to book already-taken seats — confirm exclusion or add metric. | **Include "already_taken"** as a failure-reason metric in C35 reporting. | Resolved |
| U14 | Where are ticket price and currency stored — on Movie (Requirements.md wording) or on Showtime (Implementation.md plan)? | **Showtime** — price + currency are stored per showtime (`Showtime.Price`, `Showtime.Currency`); admin sets the showtime price. Requirements.md §Ticket Price updated to match. | Resolved (approved) |

## Remaining open details (deferred by decision — resolution stage: design/implementation)

1. U8: refund edge cases and dispute handling for admin-cancelled showtimes — implementation stage.
2. U10: Phase-2 payment gateway choice — implementation stage.
3. U1: booking window boundary — open (recorded answer: booking allowed while strictly future, `starts_at > now`; not decided in this round).
4. U6: admin seat-map view — excluded from initial scope (Phase 2).

Non-essential unresolved details are deferred to design or implementation stages; no AI approvals invented (per Decision 2).

## Consistency notes

- PDF §16 vs D3: kept D3 — Reservation = booking; the C27 "group or booking ID" = the
  Reservation ID of the purchased set (human answer, point 4, Q14).
- C26/C30 aligned: `Expired` only; `Released` status removed per user decision.
- PDF §24 vs U13 (recorded override, noted earlier): U13 recorded decision stands — already_taken metric included.
- No contradictions found among C1–C13, A1–A4, C14–C37, D1–D26 after applying approved decisions.
- Sprint 7 reconciliation (D17/D18): U5 blocks edits/deletes with active bookings, while
  C21/C33 require duration changes to auto-shift showtimes and keep reservations valid;
  the duration change is the one sanctioned exception, guarded by C17 availability (D17).

## Implementation status

- Sprints 1–13 complete and verified by LocalDB smoke tests; `dotnet build` → 0
  warnings, 0 errors. Latest migration: `Sprint7_Cancellations_Notifications` (no new
  migration in Sprints 8–15).
- D13–D26 are derived implementation mechanisms (Sprint 13 gateway/disputes/seat-map,
  Sprint 14 stack, Sprint 15 stress suite), not new human-approved business rules;
  status changes to A1–A4, C1–C37 or human answers U1–U14 require explicit human approval.
- Phase 3: Sprint 14 (Docker + config hygiene) is implemented as **D25** (container run
  pending a Docker install); Sprint 15 (concurrency/stress suite) is implemented as
  **D26** with results in `docs/testing/Stress-Test-Report.md`. Sprints 16–17 (real provider,
  cloud deployment) remain **planned only** in `docs/planning/Implementation.md`. U10/U8 and the
  deployment/notification choices stay open. Later mechanisms will be recorded as
  D27+ (derived), not as a change to A1–A4, C1–C37 or U1–U14.
