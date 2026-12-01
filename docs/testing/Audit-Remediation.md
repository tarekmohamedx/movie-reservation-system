# Audit remediation, December 2026

Not deployed automatically. Merge is gated on GitHub Actions, including SQL Server tests.

- Cancellation records durable refund intent, not false completion. Worker leases requests,
  uses provider idempotency and polls provider refund status. HTTP 200 pending is not refunded.
  Failed provider refunds remain visible for operator review. No external call holds a SQL lock.
- All booking/payment/cancellation/expiry writers share a transaction-owned SQL application
  lock. This intentionally coarse demo lock favors correctness over throughput; partition by
  showtime only with a documented ordering and interleaving tests.
- Login/signup limit: 10 requests per minute per observed IP. Booking endpoints: 30 per minute
  per user; max three active holds. Host trusted-proxy setup is required for fair IP limits;
  do not trust arbitrary forwarded headers. Multiple instances need a shared edge limiter.
- New passwords require 12-128 characters. Existing users retain login, upgraded on success to
  versioned PBKDF2-SHA256 600k hashes. No forced credential reset.
- API timestamps require offsets in JSON requests and always return UTC Z. Date filters use
  Cairo day boundaries; viewer display is explicitly Cairo. Existing stored values are treated
  as UTC, consistent with the seed script. Confirm desired cinema wall times before moving data.
- Refund fields require the additive AuditRefundWorkflow migration. Existing IsRefunded rows
  are not blindly replayed, avoiding duplicate refunds. Reconcile historic false-completion
  rows against Stripe manually before any live-money use.
- Testcontainers upgraded to remove the test-only SSH.NET advisories; Stripe API version pinned.

Still outside this branch: email-outbox leasing, session-cookie/revocation design, password reset,
email verification, pagination/readiness, automated demo renewal and production deploy pipeline.
Stripe remains test-only. No real charges or live activation.
