# Movie Reservation System: Business Requirements and Flows

## 1. Users and Roles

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

---

## 2. Cinema Structure

- A cinema is a branch or location.
- A cinema can contain multiple halls.
- Each hall can have a different number of seats.

---

## 3. Halls and Seats

- Seats belong to a specific hall.
- The admin does not create every seat by hand. Instead, the admin sets the number of rows and how many seats each row has, and the system generates the seats.
- Row sizes can differ from each other (for example, row A has 8 seats, row B has 10).

---

## 4. Movies

A movie has: title, description, poster, duration, genres, and release date or other external info.

A movie can have multiple genres, and a genre can belong to multiple movies (many-to-many).

---

## 5. External Movie API

- When adding a movie, the admin can provide a movie ID or a movie name.
- The system can pull data from an external API such as TMDB, then store it locally.
- The system relies on the stored local data afterward.
- **Admin edits always take priority over the external data** (for example, a local duration set by the admin overrides the API duration).

---

## 6. Movie Availability Period

- The admin sets an **available from** and **available until** date for each movie at their cinema.
- The global release date is not used for this, since release dates differ by country.
- **Rule:** a showtime only needs to *start* within the availability window, even if it ends after the window closes (for example, an 11 PM showtime on the last day is fine even if it runs past midnight).

---

## 7. Showtimes

A showtime is: **movie + hall + start time**.

Conflicts are only checked within the same hall. Different halls can run showtimes at the same time.

---

## 8. Showtime Duration and Scheduling

- The system knows the movie's duration.
- After the movie ends, there is a fixed **10 minute internal break**, then a **15 minute post-show break**.

**Example:** a movie starting at 10:00 PM with a 2 hour runtime occupies the hall until 12:10 AM. The next showtime in that hall cannot start before 12:25 AM.

---

## 9. Showtime Conflict

The system rejects a new showtime if it conflicts with an existing one in the same hall. This covers:
- Same start time
- Overlapping duration
- Not leaving the required breaks

Different halls never conflict with each other.

---

## 10. Changing Movie Duration

- The admin can change a movie's local duration.
- If this creates a conflict with later showtimes, the system **automatically shifts** the affected showtimes. The admin does not resolve this by hand.
- The admin is notified so they can review the change.
- Existing reservations stay attached to the showtime and follow it to the new time. Affected users are notified.

---

## 11. Movie Deletion

- If a movie with existing showtimes is deleted, it does not disappear from historical data.
- Past showtimes and related history stay available.
- The movie remains in the system as a historical record.

---

## 12 and 26. User Reservation Flow

```
User -> Movie -> Cinema -> Hall -> Showtime -> Seats -> Payment -> Confirmed reservation
```

The user selects one or more seats (for example: A3, A4, A5).

---

## 13. Seat Availability

- A seat belongs to a hall, but whether it's free depends on the specific showtime.
- The same physical seat can be booked again for a different showtime in that hall.

---

## 14. Pending Reservation

- When a user selects seats and starts checkout, those seats are held as **pending for 10 minutes**.
- While pending, no other user can take those seats.
- If the 10 minutes pass without payment, the seats become available again.

---

## 15. Payment

```
User selects seats
        |
Seats become pending
        |
     Payment
     /     \
Success   Failure or timeout
   |            |
Confirmed   Released / expired
```

---

## 16. Multiple Seats

- Each seat selected becomes its own individual ticket or reservation. This lets each ticket be managed separately.
- Tickets bought together can still share a group or booking ID so it's clear they belong together.

---

## 17. Reservation Information

A confirmed ticket stores: **user, movie, cinema, hall, showtime, seat, price, and status**.

The user can view the full details of any ticket.

---

## 18. Ticket Price

- Currently, all seats in a showtime cost the same. The admin sets the showtime price.
- The price is **locked in at the moment of booking**.
- **Example:** a ticket bought at 100 EGP stays 100 EGP even if the admin later raises the showtime price to 120 EGP. Only new bookings use the new price.
- This design leaves room for future seat types, such as VIP pricing.

---

## 19. Reservation Status

| Status | Meaning |
|---|---|
| Pending | Seat is held while payment is in progress |
| Confirmed | Payment succeeded |
| Cancelled | The user cancelled it |
| Expired | Payment wasn't completed in time |
| Showtime cancelled | The reservation was affected by an admin cancelling the showtime |

> Exact status names may still change during domain modelling.

---

## 20. User Cancellation

- Users can cancel a reservation, following the system's cancellation policy.
- The exact cancellation time limit is **not decided yet**.

---

## 21. Showtime Cancellation (by Admin)

- If an admin cancels a showtime, all affected reservations are automatically affected too.
- Affected users are notified.
- The user then gets to choose:
  - Cancel the old reservation and book a different showtime, or
  - Pick another available showtime and book again.
- **Refund and payment handling for this case still needs to be designed.**

---

## 22. Showtime Rescheduling

If a showtime is automatically moved due to a scheduling change (for example 10:00 PM to 10:30 PM), existing reservations stay valid at the new time. The user is notified.

The user then gets to choose:
- Keep the reservation and attend at the new time, or
- Cancel it and book a different showtime instead.

---

## 23. My Reservations

- Users can see all of their reservations in one place: upcoming, completed, cancelled, showtime-cancelled, and expired or failed-payment records (if kept for history).
- Each ticket shows its current status.
- The user can open any ticket to see its full details.

---

## 24. Admin Reporting Needs

- Number of seats reserved and available.
- Revenue.
- Failed booking attempts, including: user, showtime, seats, time, and failure reason (payment failed, or pending expired).
- Tracking attempts to book an already-taken seat is not considered an important metric right now.

---

## 25. Notifications

- **Users** are notified whenever a change affects their reservation: a showtime is rescheduled, or a showtime is cancelled.
- **Admins** are notified when the system auto-reschedules showtimes because of a duration change, so they can review it.

---

## 27. High-Level Admin Flow

```
Admin
  |
Manage movies -> genres -> cinemas -> halls -> showtimes -> reservations -> reports
```

```
Admin changes movie duration
        |
System recalculates affected showtimes
        |
     Conflict?
     /      \
   No       Yes
    |         |
Keep      Shift showtimes -> notify admin -> notify users
schedule
```

---

## Open Items

- Exact cancellation time limit (section 20)
- Refund and payment handling for admin-cancelled showtimes (section 21)
- Final reservation status names (section 19)
