# Stress & Concurrency Test Report — Sprint 15

**Run date:** 2026-11-30 (local) · **Run ID:** `20261129222419` (UTC start
2026-11-29T22:24:19Z)
**Target:** isolated stress API on `http://localhost:5055`
**Database:** LocalDB `MovieReservationSystemStress` (dropped and recreated for this run)
**Harness:** `tests/StressHarness` (.NET 10 console) + `tests/stress/run-stress.ps1`
**Process/runbook:** [`Stress-Testing.md`](Stress-Testing.md)

> Pass thresholds in this report are the **proposed acceptance criteria** documented
> for Sprint 15. They are not requirements from `Requirements.md` and do not change
> A1–A4, C1–C37 or U1–U14.

---

## 1. Executive summary

**All five scenarios passed.** Under 50-way contention the system produced:

- **zero double bookings** — exactly one active claim per contested seat;
- **zero partial multi-seat reservations** — the winner held both requested seats;
- **zero unexpected HTTP errors** (no `500`s) in the API log;
- a safe charge/expiry race — a stale hold was rejected with `409`, marked `Expired`,
  and its seat was released; the worker expired an untouched hold in **4.74 s**;
- idempotent webhook replay — **100/100** duplicate callbacks returned `200` with
  **one** payment row;
- a 600-request browse/seat burst with **0 errors**, **p95 = 26.5 ms**, and
  **~1,227 req/s** on this machine.

No business rule or decision status changed. The result is recorded as derived
decision **D26**.

---

## 2. Environment

| Item | Value |
|------|-------|
| OS | Windows (developer machine) |
| Runtime | .NET 10 |
| API | Kestrel, `ASPNETCORE_ENVIRONMENT=Production`, HTTP only |
| Database | SQL Server LocalDB `(localdb)\MSSQLLocalDB` |
| Stress DB | `MovieReservationSystemStress` (separate from smoke DB) |
| API port | `5055` (normal app left running on `5000`/`5173`) |
| Concurrent users | 50 (`stress1`…`stress50`) |
| Hall | 1 row × 60 seats |
| Showtimes | 2026-12-02 … 2026-12-05, 18:00Z |
| API build | Release, **0 warnings / 0 errors** |
| Harness build | Debug, **0 warnings / 0 errors** |

The developer smoke database `MovieReservationSystem` was not opened by the runner.
The stress database was dropped and recreated before the run, so the numbers are from
a clean schema with migrations + the `admin/admin` seed applied at startup.

---

## 3. Results

### 3.1 Scenario 1 — 50 users race for the same seat

| Metric | Observed | Criterion | Verdict |
|--------|----------|-----------|---------|
| Successes | **1** | exactly 1 | PASS |
| `409 Conflict` | **49** | 49 | PASS |
| Other statuses | **0** | 0 | PASS |
| Active reservations after | **1** | 1 | PASS |
| Winner's active seats | **1** | 1 | PASS |

The losing 49 requests were rejected by the pre-check and/or the filtered unique index
`IX_ReservationSeats_ActiveSeatPerShowtime` and translated to `409` with the taken
seat IDs. The API log contains duplicate-key violations from the index, confirming that
DB-level enforcement (A3) was exercised. No duplicate active `ReservationSeat` row
survived.

### 3.2 Scenario 2 — 50 users race with overlapping seat pairs

Every user requested a shared anchor seat plus one private companion seat.

| Metric | Observed | Criterion | Verdict |
|--------|----------|-----------|---------|
| Successes | **1** | exactly 1 | PASS |
| `409 Conflict` | **49** | 49 | PASS |
| Other statuses | **0** | 0 | PASS |
| Active reservations after | **1** | 1 | PASS |
| Winner's active seats | **2** | 2 | PASS |

The winner holds the anchor **and** the companion seat. There was no case of a
reservation with only one seat, which is the failure mode A1/A4 forbid.

### 3.3 Scenario 3 — charge vs. expiry race

#### (a) Charge a stale hold

| Check | Observed | Verdict |
|-------|----------|---------|
| Charge HTTP status | **409** | PASS |
| Error text | `The 10-minute hold expired; seats were released.` | PASS |
| Reservation status after | **3 = Expired** | PASS |
| Seat available again | **true** | PASS |
| `ReservationSeats.ReleasedAt` rows | **1** | PASS |
| `BookingAttempts` with `PendingExpired (4)` | **1** | PASS |

The charge path rejected the stale hold **before** confirming anything and released
the seat through the same expiry routine used by the worker.

#### (b) Worker expiry with no charge

| Check | Observed | Verdict |
|-------|----------|---------|
| Final reservation status | **3 = Expired** | PASS |
| Time to expire | **4.74 s** | PASS (≤ 25 s) |
| Seat available again | **true** | PASS |
| `ReservationSeats.ReleasedAt` rows | **1** | PASS |
| `BookingAttempts` with `PendingExpired (4)` | **1** | PASS |

The worker polls every 5 seconds; 4.74 s is within one poll window plus processing
time. The reservation ended in exactly one terminal state (`Expired`), never
`Confirmed` and `Expired` together, and never a non-existent `Released` status.

### 3.4 Scenario 4 — webhook replay storm

The reservation was charged first (sandbox gateway), then the same `succeeded`
webhook was sent 100 times in parallel with the correct `X-Gateway-Secret`.

| Metric | Observed | Criterion | Verdict |
|--------|----------|-----------|---------|
| HTTP `200` responses | **100 / 100** | 100 | PASS |
| Non-`200` responses | **0** | 0 | PASS |
| Payment rows | **1** | 1 | PASS |
| Payment status | **Received** | Received | PASS |
| Refunded | **false** | false | PASS |

Because the charge had already confirmed the reservation, the webhook exercised the
“already processed → `noop`” branch. It proves replay does not create a second
payment or change state. It does **not** prove the “webhook confirms a still-Pending
reservation” path; that path uses the same conditional update and is recommended as a
follow-up test (see §6).

### 3.5 Scenario 5 — browse + seat-read burst

20 workers × 15 iterations × 2 requests (`GET /movies?date=…`,
`GET /showtimes/{id}/seats`).

| Metric | Observed |
|--------|----------|
| Requests | **600** |
| Errors | **0** (0.00 %) |
| p50 | **10.3 ms** |
| p95 | **26.5 ms** |
| p99 | **168.9 ms** |
| Max | **195.0 ms** |
| Throughput | **1,227.5 req/s** |
| Wall time | **0.49 s** |

The tail (p99/max) is based on only 600 samples collected in half a second, so it is
dominated by a few JIT/GC/LocalDB scheduling outliers rather than a stable
steady-state percentile. Treat the p50/p95 as indicative and the throughput as a
local ceiling, not a production capacity number.

---

## 4. Log review

- **No HTTP 500 responses** and no unhandled exceptions.
- **92 expected duplicate-key `fail:` pairs** were logged by EF Core. These are the
  losing attempts in scenarios 1 and 2 that reached the DB unique index (49 + 49 losers
  in total; the other 6 were caught by the controller's `TakenSeatsAsync` pre-check).
  Each was caught by `ReservationController.Create` and returned as `409`. They are
  correctness-positive but noisy at `fail:` level.
- **4 warnings:**
  1. `DEV SEED ADMIN CREATED` — expected on a fresh stress database (C13).
  2. `Failed to determine the https port for redirect` — expected; the stress API is
     HTTP-only.
  3. Two × EF `MultipleCollectionIncludeWarning (20504)` — the admin/report queries
     include more than one collection. Not a correctness issue; see recommendations.

---

## 5. What this proves

| Invariant | Evidence |
|-----------|----------|
| A1 — multi-seat booking is all-or-nothing | S2: one winner, both seats, no partial rows |
| A2 — one active owner per seat/showtime | S1/S2: exactly one success; unique index rejected the rest |
| A3 — database-level integrity | Duplicate-key violations came from the DB index, not app-only checks |
| A4 — atomic multi-seat claim | S2 winner has the complete pair; losers left no rows |
| C26 — expiry releases seats and cannot overwrite a confirmation | S3a/S3b: `Expired` + `ReleasedAt`, charge rejected with `409` |
| C29 — charge uses locked seat prices | Charge path computes the amount from `PriceLocked`; this run did not change a showtime price, so it is code-inspected rather than exercised |
| D22 — webhook idempotency | S4: 100 replays → 1 payment, all `200` |

---

## 6. Recommendations (non-blocking)

1. **Keep this suite as a regression gate.** Run it before payment-provider work and
   before deployment. Add it to CI once a SQL Server service/container is available.
2. **Reduce expected log noise.** The 92 handled unique violations are logged at
   `fail:` by EF. Filter
   `Microsoft.EntityFrameworkCore.Update` duplicate-key events to `Debug`, or detect
   the conflict before `SaveChanges` where practical, so real failures stand out.
3. **Consider `AsSplitQuery()`** for admin reservation/report queries that include
   multiple collections (EF warning 20504). Measure before changing; correctness is
   unaffected.
4. **Add two follow-ups:** (a) a webhook that confirms a still-Pending reservation
   (rather than replaying after a charge), and (b) a mixed read/write load profile
   that includes booking and payment, not just reads.
5. **Re-run against the Docker SQL Server stack** once Docker Desktop is installed
   (Sprint 14's pending item), to validate the Linux SQL Server path.
6. **Do not treat these numbers as an SLA.** A production capacity test needs a
   separate environment, multiple API instances, TLS/proxy, and a longer soak.

---

## 7. Reproduce

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests\stress\run-stress.ps1 -Users 50
```

Expected console shape:

```
[S1] success=1 conflict=49 other=0 active=1 winnerSeats=1
[S2] success=1 conflict=49 other=0 active=1 winnerSeats=2
[S4] webhook200=100/100 payments=1 status=Received
[S5] requests=600 errors=0 p95=26.5ms throughput=1227.5/s
[S3] charge stale hold -> 409 (The 10-minute hold expired; seats were released.)
[S3] worker expiry -> status=3 after 4.74s seatAvailable=True released=1 attempts=1
[S3] pass=True
```

Raw evidence: `tests/stress/results.json` and `tests/stress/scenario3.json`.

---

## 8. Conclusion

The seat-claim invariant and the expiry/payment boundary held under the tested
concurrency. There is no evidence of double booking, partial reservations, duplicate
payments, or a charge succeeding on an expired hold. From a concurrency-correctness
standpoint, the system is ready for the next phase; Sprint 16 still depends on the
human decisions **U10** (real provider) and **U8** (chargeback/reversal policy), which
this sprint did not touch.
