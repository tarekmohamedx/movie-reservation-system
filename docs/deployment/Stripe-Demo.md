# Stripe test-mode demo rollout

Deployed December 1, 2026 (Africa/Cairo).

- Frontend: https://theaterseat-demo.pages.dev
- API health: https://theaterseat.runasp.net/health
- Backend: ASP.NET Core 10 on MonsterASP.NET, SQL Server.
- Frontend: React/TypeScript/Vite on Cloudflare Pages.

## Configuration

Backend environment variables:

- `PaymentGateway__Provider=Stripe`
- `Stripe__SecretKey`: test secret key from a secret store, never commit it.
- `Stripe__WebhookSecret`: destination signing secret from a secret store.
- `Stripe__FrontendBaseUrl=https://theaterseat-demo.pages.dev`

Webhook URL: `https://theaterseat.runasp.net/payments/stripe/webhook`.
Subscribed events: `checkout.session.completed`, `checkout.session.async_payment_succeeded`.
The current Stripe API uses `allowed_payment_method_types` when creating Checkout sessions.

Frontend build: `VITE_API_BASE_URL=https://theaterseat.runasp.net`,
`VITE_DEMO_MODE=true`, `VITE_PAYMENT_PROVIDER=stripe`.

## Deployment warning

The current backend was published by uploading compiled Release DLLs through the host file manager.
The host's old connected Git deployment still points to `deploy-prep`. Do not click its
**Build & publish** without first selecting the intended source or preparing a new manual
release: it would overwrite this deployment with the older branch.

Cloudflare's dashboard ZIP upload stalled, so Pages was deployed with Wrangler using a
short-lived account-scoped Pages Edit token. Both temporary tokens used during this rollout
were deleted after their deployments. No persistent deployment token was added to the repo.

## Verification

- Backend build and frontend production build passed.
- Nine Stripe signature/amount unit tests passed.
- Hosted Checkout success: 120 EGP test payment, signed webhook, one payment receipt,
  reservation Confirmed and displayed in the frontend.
- Hosted Checkout decline: error displayed, no confirmation or receipt; the original hold
  stays active until its normal expiry. This retry behavior was approved for the demo.
- Signed replay: HTTP 200 and still one payment receipt, no duplicate insert.
- Unsigned webhook: HTTP 400.
- API health: healthy.
- Countdown parsing now treats timezone-less hold expiry values as UTC and avoids
  the callback-driven refresh loop. Checked in the deployed UI.

The full Docker/SQL integration suite was not rerun for this rollout. Late-payment refund
logic is implemented but its full hosted-Checkout path was not exercised in this rollout.
No real payment, live key, live activation or paid hosting change was made.
