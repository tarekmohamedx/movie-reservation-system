# Security Issues — Movie Reservation System (Sprint 1 scope)

## Scenarios & risks (Sprint 1)

| # | Scenario | Risk | Mitigation (scope) |
|---|---|---|---|
| S1 | Unprotected admin endpoints | Privileged data/actions accessible to any authenticated (or anonymous) user | Role-based guards, Sprint 2 (C3); Sprint 1: design guard middleware |
| S2 | Brute force / credential stuffing | Weak credentials cracked, account takeover | PBKDF2/bcrypt + per-user salt (Sprint 2); dev creds for seed only; rate limiting decided during implementation |
| S3 | Admin seed credentials (C13) | Default dev credentials shipped in production or leaked | Seed password hashes valid, flagged as dev-only, logged loudly on first login; do not ship "admin/admin" to prod |
| S4 | Secrets exposure (DB conn string, TMDB API key) | Attackers use leaked keys for unauthorized access; secrets readable by attackers | App config via env/secret manager; no keys committed (Sprint 2); note: appsettings.json local only |
| S5 | PII / sensitive data in logs | Passive leakage of users' data, passwords, hashes | Never log passwords/hashes; log user IDs, not PII; Sprint 1 audit during log statement review |
| S6 | External API key abuse (TMDB) | Key used by third parties (quota theft) | Key scope limited to required endpoints; stored in env/secret manager (Sprint 2) |
| S7 | Stored/reflected XSS via external fields (title, poster URL, description) | Admin-supplied or TMDB-supplied HTML/JS executed in UI | Store fields as-is (backend); UI (out of scope) escapes on render; API sets `Content-Type: text/plain` for text bodies (Sprint 3+) |
| S8 | Input validation (admin flows) | Malformed data (negative prices, bad dates, nulls, length abuse) | Model validation + max lengths (Sprint 3, 4) |
| S9 | Race conditions (double-booking) — active risk register | A2/A3 violations under concurrency | Conditional unique indexes + DB-level enforcement (A3, Sprint 5); Sprint 1: capture as Sprint 5 TODO |
| S10 | Outbox + SMTP relay | Stolen SMTP credentials, message content theft | TLS-only SMTP, app password (Sprint 7) |
| S11 | Unbounded DB/API surfaces | DoS via admin endpoints, queries | Route limits + validation; rate limiting (Sprint 2) |

## Key scenarios to verify (Sprint 1)

- TMDB returns unexpected JSON or HTTP 500 — no partial state stored; error surfaces cleanly; admin can retry (Sprint 3).
- API returns valid-shaped but malicious/None `genres` arrays, `poster` paths — stored as-is; UI escapes (Sprint 3, 7).
- Health endpoint exposed unauthenticated — if added, document (no auth by design).
- Dev credentials logged on first login — confirmed flag; Sprint 2.
