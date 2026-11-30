# Requirements — Movie Reservation System

## Product scope (confirmed)

Backend system for a movie reservation service. Users browse movies/showtimes, reserve
seats, and manage reservations; admins manage movies, genres, cinemas, halls, showtimes,
and reservations, and generate reports.

Sources (confirmed):
- Roadmap: https://roadmap.sh/projects/movie-reservation-system
- User-provided: `docs/requirements/movie_reservation_requirements.md` (PDF converted to Markdown)

Key human decisions recorded in Decision-Log.md (version 4 — point 4 answers).

## Users and Roles

**User can:**
- Sign up and log in
- Browse movies and showtimes
- View seats
- Reserve seats
- View reservation history and ticket details
- Cancel reservations under the cancellation policy

**Admin can:**
- Manage movies, genres, cinemas, halls, showtimes, and reservations
- View reports
- Promote users to admin

## Cinema Structure

- A cinema is a branch or location.
- A cinema can contain multiple halls.
- Each hall can have a different number of seats (its own layout/capacity).

## Halls and Seats

- Seats belong to a specific hall.
- The admin does not create every seat by hand. Instead, the admin sets the number of
  rows and how many seats each row has, and the system generates the seats.
- Row sizes can differ from each other (for example, row A has 8 seats, row B has 10).

## Movies

- A movie has: title, description, poster, duration, genres, and release date or other
  external info.
- A movie can have multiple genres, and a genre can belong to multiple movies
  (many-to-many).

## External Movie API

- When adding a movie, the admin can provide a movie ID or a movie name.
- The system can pull data from an external API such as TMDB, then store it locally.
- The system relies on the stored local data afterward.
- **Admin edits always take priority over the external data** (for example, a local
  duration set by the admin overrides the API duration).

## Movie Availability Period

- The admin sets an **available from** and **available until** date for each movie at
  their cinema.
- Global release dates are not used for availability; availability is per cinema.
- **Rule:** a showtime only needs to *start* within the availability window, even if it
  ends after the window closes (for example, an 11 PM showtime on the last day is fine
  even if it runs past midnight).

## Showtimes

- A showtime is: **movie + hall + start time**.
- Conflicts are only checked within the same hall. Different halls can run showtimes at
  the same time.

## Showtime Duration and Scheduling

- The system knows the movie's duration.
- After the movie ends, there is a fixed **10 minute internal break**, then a
  **15 minute post-show break**.
- **Example:** a movie starting at 10:00 PM with a 2-hour runtime occupies the hall
  until 12:10 AM. The next showtime in that hall cannot start before 12:25 AM.

## Showtime Conflict

- The system rejects a new showtime if it conflicts with an existing one in the same
  hall. This covers:
  - Same start time
  - Overlapping duration
  - Not leaving the required breaks
- Different halls never conflict with each other.

## Changing Movie Duration

- The admin can change a movie's local duration.
- If this creates a conflict with later showtimes, the system **automatically shifts**
  the affected showtimes. The admin does not resolve this by hand.
- The admin is notified so they can review the change.
- Existing reservations stay attached to the showtime and follow it to the new time.
  Affected users are notified.

## Movie Deletion

- If a movie with existing showtimes is deleted, it does not disappear from historical
  data. Past showtimes and related history stay available; the movie remains in the
  system as a historical record.

## Reservation Flow (User)

```
User → Movie → Cinema → Hall → Showtime → Seats → Payment → Confirmed reservation
```

The user selects one or more seats (for example: A3, A4, A5).

- **Booking window (U1):** booking is allowed while the showtime is strictly future
  (`starts_at > now`).

## Seat Availability

- A seat belongs to a hall, but whether it's free depends on the specific showtime.
- The same physical seat can be booked again for a different showtime in that hall.

## Pending Reservation

- When a user selects seats and starts checkout, those seats are held as **pending
  for 10 minutes**.
- While pending, no other user can take those seats.
- If the 10 minutes pass without payment, the seats become available again.

## Payment

- Payment is **required to reach Confirmed**: while seats are pending, the user must
  complete payment within the 10-minute hold (C25); if no payment is completed, the
  seats are released and the attempt fails (failure path per C26).
- Success → **Confirmed**; Failure or timeout → **Expired** (per C26).
- Expired reservations release their associated seats back to availability.

## Multiple Seats

- Tickets bought together are grouped under a single booking — the **Reservation**
  (D3), which can contain multiple seats through ReservationSeat records; the shared
  "group or booking ID" is the Reservation ID of the purchased set.

## Reservation Information

A confirmed ticket stores: **user, movie, cinema, hall, showtime, seat, price, and
status**.

The user can view the full details of any ticket.

## Ticket Price

- Currently, all seats in a showtime cost the same. The admin sets the showtime price.
- The price is **locked in at the moment of booking**.
- **Example:** a ticket bought at 100 EGP stays 100 EGP even if the admin later raises
  the showtime price to 120 EGP. Only new bookings use the new price.
- This design leaves room for future seat types, such as VIP pricing.
- Stored as **decimal + currency**, both on the **Showtime** (approved — Decision Log U14;
  this supersedes the earlier "currency field on Movie" wording). Rounding: half-up to 2
  decimals on entry and at lock time (D21); no fractional units below 2 decimals.

## Reservation Status

| Status | Meaning |
|---|---|
| Pending | Seat is held while payment is in progress |
| Confirmed | Payment succeeded |
| Cancelled | The user cancelled it |
| Expired | Payment wasn't completed in time |
| Showtime cancelled | The reservation was affected by an admin cancelling the showtime |

Names confirmed (U9): Pending, Confirmed, Cancelled, Expired, Showtime cancelled.

## User Cancellation

- Users can cancel a reservation, following the system's cancellation policy.
- Cancellation is allowed until **30 minutes before showtime starts** (grace period =
  30 min, approved via U7); cancellation is **rejected** during the final 30 minutes
  before start and after showtime starts. (Booking window, U1, remains: booking is
  allowed while the showtime is strictly future, `starts_at > now`.)

## Admin Showtime Cancellation

- If an admin cancels a showtime, all affected reservations are automatically affected
  too. Affected users are notified.
- The user then gets to choose:
  - Cancel the old reservation and book a different showtime, or
  - Pick another available showtime and book again.
- **Refund and payment handling for this case (U8): full refund** of the ticket price
  to the original payment (offline receipts phase 1; reversal and dispute handling TBD).

## Showtime Rescheduling

If a showtime is automatically moved due to a scheduling change (for example 10:00 PM
to 10:30 PM), existing reservations stay valid at the new time. The user is notified.

The user then gets to choose:
- Keep the reservation and attend at the new time, or
- Cancel it and book a different showtime instead.

## My Reservations

- Users can see all of their reservations in one place: upcoming, completed, cancelled,
  showtime-cancelled, and expired or failed-payment records (if kept for history).
- Each ticket shows its current status.
- The user can open any ticket to see its full details.

## Admin Reporting Needs

- Seats reserved and available (per showtime/hall).
- Revenue (locked-in ticket prices of confirmed reservations).
- Failed booking attempts, including: user, showtime, seats, time, and failure reason
  (payment failed, or pending expired).
- Failed booking attempts include **already_taken** attempts (metric per U13).

## Notifications

- **Users** are notified whenever a change affects their reservation: a showtime is
  rescheduled, or a showtime is cancelled.
- **Admins** are notified when the system auto-reschedules showtimes because of a
  duration change, so they can review it.

## Admin Flows

High-level:

```
Admin
  |
Manage movies → genres → cinemas → halls → showtimes → reservations → reports
```

Duration change:

```
Admin changes movie duration
        |
System recalculates affected showtimes
        |
      Conflict?
      /      \
    No       Yes
     |         |
Keep      Shift showtimes → notify admin → notify users
schedule
```

## Admin Policy on Changes with Active Bookings

- Movie/showtime changes and deletes with active bookings are **blocked** (U5) — users
  are not surprised mid-cycle; the C33 rescheduling flow remains the approved path for
  moving showtimes.
- Movies are soft-deleted; past showtimes/history remain (C22).
- Full refund + offline-receipts handling applies when admins cancel showtimes (U8).

## Outside the initial scope

- Seat classes/tiers for differentiated pricing (open — room for future, e.g., VIP).
- Frontend UI was outside the original roadmap scope ("You are required to build backend
  system") but was added in Phase 2 (Sprints 9–13) with human approval.
- Admin seat-map view was excluded from initial scope (U6); a derived admin occupancy
  view was added in Sprint 13 (D24) without changing the original scope decision.
- Notification delivery mechanisms (delivery mechanism unspecified in requirements).

## Open questions / ambiguities (deferred to design/implementation stages)

1. U8 — full refunds + dispute *recording* are implemented as derived mechanisms (D16,
   D23). Chargebacks/reversals and external money movement remain open.
2. U10 — a gateway adapter with a local sandbox provider is implemented as a derived
   mechanism (D14, D22). The choice of a **real** payment provider remains a human
   decision and is still open.
3. U6 — admin seat-map occupancy view implemented as derived mechanism (D24).
4. U1 (booking window boundary — `starts_at > now` vs `>= now`): not decided in this round (recorded answer: strictly future).
5. U4 (money rounding) — resolved: half-up to 2 decimals (D21).

Non-essential unresolved details are deferred to design or implementation stages; no AI approvals invented (see Decision Log, Decision 2).
