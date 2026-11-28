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

---

## Dependency vulnerabilities (NuGet audit) — found & fixed 2026-11-28

Build-time `NU1902`/`NU1903` warnings are NuGet's audit: they mean a package version in the
dependency graph has a **known published CVE**. They are not caused by our code, but the
vulnerable code is shipped inside the app, so they were fixed in Sprint 3.

| Package | Was | Advisory | Severity | Impact | Fixed in | Action taken |
|---|---|---|---|---|---|---|
| `Microsoft.OpenApi` | 2.0.0 | CVE-2026-49451 / GHSA-v5pm-xwqc-g5wc | High (7.5) | Circular `$ref` in a crafted OpenAPI document causes stack overflow → process termination, when parsing untrusted OpenAPI docs | 2.7.5 | Direct `PackageReference` pinned in `Api.csproj` |
| `System.Security.Cryptography.Pkcs` | 9.0.4 | CVE-2026-84008 / GHSA-846f-f764-76mx | High (7.5) | `SignedCms.CheckSignature` reparses attacker-controlled X.509 → quadratic CPU exhaustion (DoS) | 9.0.21 | Pinned 9.0.23 in `Infrastructure.csproj` |
| `System.Security.Cryptography.Pkcs` | 9.0.4 | GHSA-2fmv-rv2c-59x7 | Moderate | See advisory | 9.0.23 | Same pin |
| `System.Security.Cryptography.Xml` | 9.0.0 | CVE-2026-32203 / GHSA-6588-8gv4-xfgh | High (7.5) | `EncryptedXml` stack-based buffer overflow → DoS | 9.0.15 | Pinned 9.0.23 |
| `System.Security.Cryptography.Xml` | 9.0.0 | + 8 further advisories (GHSA-23rf-6693-g89p, -7hqp-7c5m-4vq6, -8q5v-6pqq-x66h, -c399-9853-6jmj, -cvvh-rhrc-wg4q, -g8r8-53c2-pm3f, -mmjf-rqrv-855v, -r955-8q5j-3h83) | High | See advisories | 9.0.23 | Same pin |

**Why these appeared:** all three arrived transitively — `Microsoft.OpenApi` via
`Microsoft.AspNetCore.OpenApi`, and the two cryptography packages via
`Microsoft.Data.SqlClient` (pulled in by `Microsoft.EntityFrameworkCore.SqlServer`).
Pinning a direct, patched `PackageReference` overrides the transitive version.

**Actual exposure before the fix (honest assessment):** low. All three are
parser/DoS issues that require the app to parse attacker-supplied OpenAPI or X.509
documents, which this API never does. Fixed anyway — a clean audit is a free
regression guard, and the next dependency bump would otherwise silently reintroduce them.

**Verification (do this after any package change):**

```powershell
dotnet list src\MovieReservationSystem.Api\MovieReservationSystem.Api.csproj package --vulnerable --include-transitive
dotnet build src\MovieReservationSystem.Api\MovieReservationSystem.Api.csproj
```

Current state: `dotnet build` → **0 warnings, 0 errors**; vulnerable-package check → none.

**Known limitation:** `dotnet list package --vulnerable` reports per-project and can miss
advisories that only surface during build; treat the build warnings as the source of truth.
