# Stress & Concurrency Testing — Process and Runbook

**Sprint 15 / derived decision D26.** This document explains how the concurrency
suite works, how to run it, and how to read its output. The results of the recorded
run are in [`Stress-Test-Report.md`](Stress-Test-Report.md).

> The suite verifies **implementation invariants** (A1–A4, C26, C29). It does not
> introduce new business rules. Numeric pass thresholds below are **test acceptance
> criteria proposed for this sprint**, not requirements from `Requirements.md`.

---

## 1. What is tested

| # | Scenario | Invariant under test |
|---|----------|----------------------|
| 1 | 50 users book the **same seat** at the same instant | A2/A3: exactly one active claim; everyone else gets `409` with `takenSeats` |
| 2 | 50 users book **overlapping seat pairs** at the same instant | A1/A4: all-or-nothing; one winner holds both seats, no partial reservation |
| 3 | Charge and expiry race on a stale hold | C26: a stale hold becomes `Expired`, seats are released, charge returns `409`; the worker expires an untouched hold within its poll window |
| 4 | 100 duplicate gateway webhooks | D22: replay is idempotent; one payment row, no duplicate confirmation |
| 5 | 20 workers × 15 iterations of browse + seat reads | Baseline latency/error profile (not a capacity benchmark) |

Booking concurrency is covered by scenarios 1–2. Scenario 5 deliberately exercises
the read paths (movie list + seat availability) so it does not create hundreds of
reservations.

---

## 2. Safety: the smoke database is never touched

The suite runs against a **separate LocalDB database**:

```
Server=(localdb)\MSSQLLocalDB;Database=MovieReservationSystemStress;Trusted_Connection=True;TrustServerCertificate=True;
```

- The developer database `MovieReservationSystem` is not opened by the runner.
- By default the runner **drops and recreates** `MovieReservationSystemStress` before
  each run, so results are repeatable and old test rows do not accumulate.
- The API is started on **port 5055** so it can run alongside the normal API on 5000.
- Use `-KeepDatabase` to reuse the stress database (faster, but data accumulates).
- The stress users (`stress1`…`stressN`, password `secret123`) and the webhook secret
  exist only in the isolated database / local config. They are not production secrets.

To remove the stress database manually:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -Q "ALTER DATABASE [MovieReservationSystemStress] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [MovieReservationSystemStress];"
```

If `sqlcmd` is not installed, run `run-stress.ps1` again (it drops the DB first) or use
SQL Server Management Studio / Azure Data Studio.

---

## 3. Prerequisites

- .NET 10 SDK
- SQL Server LocalDB (`sqllocaldb info` should list `MSSQLLocalDB`)
- Windows PowerShell 5.1+ (the scripts use `Start-Process`, `System.Data.SqlClient`
  and `curl.exe`)
- `curl.exe` (bundled with Windows 10/11)

The normal API/frontend do **not** need to be running. If they are, leave them alone —
the stress API uses port 5055 and its own database.

---

## 4. Files

| Path | Purpose |
|------|---------|
| `tests/StressHarness/StressHarness.csproj` | .NET 10 console harness |
| `tests/StressHarness/Program.cs` | Setup + scenarios 1, 2, 4, 5; writes `results.json` |
| `tests/stress/run-stress.ps1` | Orchestrator: drop DB → build → start API → run harness → run expiry race → stop API |
| `tests/stress/expired-hold.ps1` | Scenario 3 (charge vs. expiry, worker expiry) |
| `tests/stress/results.json` | Generated: scenarios 1, 2, 4, 5 |
| `tests/stress/scenario3.json` | Generated: scenario 3 |
| `tests/stress/logs/api.log` | Generated: stress API log |
| `tests/stress/api-build/` | Generated: Release build used by the runner (git-ignored) |

`results.json` and `scenario3.json` are kept as evidence of the recorded run.
`api-build/` and `logs/` are git-ignored.

---

## 5. Run it

From the repository root:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests\stress\run-stress.ps1
```

Options:

```powershell
# more concurrent users (scenarios 1 and 2)
powershell -NoProfile -ExecutionPolicy Bypass -File tests\stress\run-stress.ps1 -Users 100

# different port
powershell -NoProfile -ExecutionPolicy Bypass -File tests\stress\run-stress.ps1 -Port 5066

# keep the stress database between runs
powershell -NoProfile -ExecutionPolicy Bypass -File tests\stress\run-stress.ps1 -KeepDatabase
```

The harness can also be run by hand against an already-running stress API:

```powershell
dotnet build tests\StressHarness\StressHarness.csproj -c Debug
dotnet tests\StressHarness\bin\Debug\net10.0\StressHarness.dll `
  --base http://localhost:5055 --users 50 `
  --secret DEV_ONLY_CHANGE_ME_gateway_webhook_secret `
  --out tests\stress\results.json
```

`expired-hold.ps1` needs the same API plus a connection string, and reads
`showtime3` from `results.json`:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests\stress\expired-hold.ps1 `
  -BaseUrl http://localhost:5055 `
  -ConnectionString "Server=(localdb)\MSSQLLocalDB;Database=MovieReservationSystemStress;Trusted_Connection=True;TrustServerCertificate=True;" `
  -ResultsPath tests\stress\results.json `
  -OutPath tests\stress\scenario3.json
```

---

## 6. What the runner does, step by step

1. **Drops** `MovieReservationSystemStress` (unless `-KeepDatabase`).
2. **Builds** the API in `Release` to `tests/stress/api-build` (Release avoids file
   locks if the normal Debug API is running).
3. **Builds** the harness.
4. **Starts** the API with:
   - `ASPNETCORE_ENVIRONMENT=Production`
   - `ASPNETCORE_URLS=http://localhost:5055`
   - `ConnectionStrings__DefaultConnection` → stress database
   - `Cors__AllowedOrigins=http://localhost:5173`
   - `PaymentGateway__WebhookSecret=DEV_ONLY_CHANGE_ME_gateway_webhook_secret`
5. **Waits** for `GET /health` → `200` (up to 60 s). Migrations and the admin seed
   run automatically at startup.
6. **Runs the harness.** Setup creates a cinema, a 60-seat hall, a movie available
   `2026-11-01`…`2026-12-31`, four showtimes (2026-12-02…05 at 18:00Z), and
   `stress1`…`stressN` users. Then scenarios 1, 2, 4, 5 run.
7. **Runs the expiry race** (`expired-hold.ps1`): creates two holds on showtime 3,
   backdates `ExpiresAt` directly in the stress DB, then checks the charge and worker
   paths.
8. **Stops** the stress API in a `finally` block and prints the result paths.

If the API fails to become healthy, the runner prints the tail of `api.log` and
`api.err.log`.

---

## 7. Scenario details

### Scenario 1 — same-seat race

- All N users wait on a barrier, then `POST /reservations` for the same seat.
- Expected: `success = 1`, `conflict409 = N − 1`, `other = 0`.
- The filtered unique index `IX_ReservationSeats_ActiveSeatPerShowtime` is the final
  arbiter; the controller translates the duplicate-key violation into `409` with
  `takenSeatIds` / `takenSeats`.
- A final admin query confirms exactly one active reservation and one active seat.

### Scenario 2 — multi-seat atomicity

- Each user requests `{anchor, ownCompanion}`; the anchor is shared by everyone.
- Expected: `success = 1`, `conflict409 = N − 1`, winner's active seats = `2`.
- A partial write would show up as a winner with one seat or an extra active
  reservation; the harness records both.

### Scenario 3 — charge vs. expiry

Two independent checks on showtime 3:

1. **Stale charge:** create a hold, backdate `ExpiresAt` by one minute, then
   `POST /payments/{id}/charge`.
   - Expected: `409`, error contains “hold expired”, reservation status `Expired` (3),
     seat available again, `ReservationSeats.ReleasedAt` set, one
     `BookingAttempts` row with `Reason = PendingExpired (4)`.
2. **Worker expiry:** create a second hold, backdate it, do **not** charge.
   - Expected: the `PendingExpiryWorker` (5-second poll) moves it to `Expired` within
     25 s, releases the seat, and records the same attempt row.
   - The observed time is reported as `expiredAfterSeconds`.

### Scenario 4 — webhook replay

- Charge a reservation first, then send the same `succeeded` webhook 100× in parallel
  with the correct `X-Gateway-Secret`.
- Expected: `100/100` responses `200`, exactly one payment row, status `Received`.
- Because the reservation is already `Confirmed` by the charge, this exercises the
  “already processed → noop” branch. It does **not** test a webhook confirming a
  still-Pending reservation; that path shares the same conditional update and is
  covered indirectly by scenario 3.

### Scenario 5 — browse/seat load

- 20 workers × 15 iterations; each iteration does `GET /movies?date=…` and
  `GET /showtimes/{id}/seats`.
- Records p50/p95/p99/max, throughput, error count and wall time.
- This is a **local smoke load**, not a capacity benchmark: one API process, LocalDB,
  no TLS/proxy/network latency.

---

## 8. Pass criteria used for this run

| Check | Criterion |
|-------|-----------|
| S1 | exactly 1 success; N−1 `409`; 0 other statuses; 1 active reservation |
| S2 | exactly 1 success; N−1 `409`; 0 other; winner holds both seats |
| S3 charge | `409` + `Expired` + seat available + `ReleasedAt` set + `PendingExpired` attempt |
| S3 worker | `Expired` within 25 s (5 s poll + margin) + seat released |
| S4 | 100/100 `200`; exactly 1 payment |
| S5 | 0 unexpected errors; p95 reported (no hard SLA) |

These thresholds are **proposed acceptance criteria for the stress suite**. Confirm
or change them as human acceptance criteria before treating them as project
requirements.

---

## 9. Reading the output

`results.json` contains:

- `runId`, `generatedAtUtc`, `baseUrl`, `users`
- `setup` — IDs of the cinema/hall/movie/showtimes
- `scenario1_sameSeatRace`, `scenario2_multiSeatAtomicity`,
  `scenario4_webhookReplay`, `scenario5_load`

`scenario3.json` contains `chargeOnStaleHold` and `workerExpiry` objects with the
observed status codes, reservation status, seat availability, released row counts,
attempt counts, elapsed seconds and a per-check `pass` flag.

The API log is expected to contain:

- `DEV SEED ADMIN CREATED` on a fresh database (C13);
- `Failed to determine the https port for redirect` (the stress host is HTTP-only);
- EF `fail:` entries for duplicate-key violations — these are **losing race attempts
  that reached the DB unique index** (some losers are caught earlier by the controller's
  pre-check), caught and returned as `409`. They are not unhandled errors.

Any `HTTP 500`, unhandled exception or unexpected status should be treated as a
failure even if the aggregate counters look right.

---

## 10. Troubleshooting

| Symptom | Cause / fix |
|---------|-------------|
| `API did not become healthy` | Port 5055 already in use, LocalDB stopped, or migration failure. Check `tests/stress/logs/api.err.log` and `api.log`. |
| `Cannot open database` | LocalDB not running: `sqllocaldb start MSSQLLocalDB`. |
| Build fails with a file lock | The normal API is running from `bin/Debug`; the runner already builds `Release`. Stop the other process or rebuild. |
| `drop database` fails | Another process is connected to the stress DB; the runner uses `SINGLE_USER WITH ROLLBACK IMMEDIATE`, but a second stress API can still block it. Stop it first. |
| `curl.exe` hangs | A system proxy is intercepting localhost. `curl.exe` is used instead of `Invoke-WebRequest` for this reason; check `NO_PROXY`. |
| Harness login fails | The database was kept from an older run with different users. Re-run without `-KeepDatabase` or sign up manually. |

---

## 11. Not covered (by design)

- Multi-instance API / load-balanced deployment.
- SQL Server on a separate host, network latency, TLS termination.
- Sustained soak testing (hours) and memory-leak profiling.
- Real payment-provider traffic (gated on U10/U8 — Sprint 16).
- CI wiring. The suite is runnable locally today; adding it to CI is a later
  infrastructure task (it needs a SQL Server service or the Docker stack).
