# Deploying the demo (MonsterASP.NET free plan + Cloudflare Pages)

Free-tier demo: API and SQL Server database on MonsterASP.NET, React frontend on Cloudflare
Pages. Free plan limits (checked 2026-11-30): 1 website with 256 MB RAM, one 1 GB SQL Server
database, shared servers, no always-on (the site sleeps when idle, so the first request after a
pause is slow), no backups, EU datacenter. See https://www.monsterasp.net/Pricing/ and
https://help.monsterasp.net/getting-started/first-steps/free-vs-premium.

Secrets are set as environment variables on the host. Nothing secret is committed.

## 1. MonsterASP.NET (API + database)

1. Create a **Free** website (.NET 10) and a **Free** SQL Server database in the same
   plan. Free and Premium cannot share a database.
2. Database > Users > *Connection string*: copy the **Local** string (website and database are
   both hosted there). Use the **Remote** string only to connect from your own PC.
3. Website > Scripting > Environment variables. Add (then press *Restart application*):

   | Name | Value |
   | --- | --- |
   | `ASPNETCORE_ENVIRONMENT` | `Production` |
   | `ConnectionStrings__DefaultConnection` | the local connection string |
   | `Jwt__Key` | a new random string, 32+ characters |
   | `PaymentGateway__WebhookSecret` | a new random string |
   | `Cors__AllowedOrigins` | the Cloudflare Pages URL, e.g. `https://yourproject.pages.dev` |
   | `Seed__AdminUsername` | your admin username |
   | `Seed__AdminPassword` | a strong password (used only when no admin exists yet) |
   | `Tmdb__ApiKey` | optional, for the TMDB search in Admin |

   In `Production` the API refuses to start if `Jwt__Key` or the webhook secret still has the
   development value.
4. Website > Git deploy: repository URL `https://github.com/<user>/movie-reservation-system.git`,
   branch `master`, type **Build .NET app**, choose the `MovieReservationSystem.Api` project, then
   *Pull latest* and *Build & publish*. On start the API applies the EF migrations and creates the
   admin. Free plan has no auto-deploy: pull and publish by hand after each change.
5. Ask support (ticket) to enable HTTPS for the free site (the Free plan needs this), after
   the first publish. Check `https://<site>.runasp.net/health`.

## 2. Demo data

From any PC with Node 18+:

```bash
API_URL=https://<site>.runasp.net ADMIN_USER=<admin> ADMIN_PASSWORD=<password> node scripts/seed-demo.mjs
```

Add `SEED_USE_TMDB=1` (and set `Tmdb__ApiKey` on the host) to pull real titles, posters and runtimes.

## 3. Cloudflare Pages (frontend)

Connect the GitHub repository. Root directory `frontend`, build command `npm run build`, output
directory `dist`. Build variables: `VITE_API_BASE_URL=https://<site>.runasp.net` and
`VITE_DEMO_MODE=true` (shows the "payments are simulated" banner). `frontend/public/_redirects`
makes page refreshes work. Set `Cors__AllowedOrigins` on the API to the resulting `*.pages.dev` URL.

## Known limitations of the free setup

- The site sleeps when idle; the first load can take a while. The background worker that expires
  unpaid 10-minute holds only runs while the site is awake. Expired holds are still rejected when
  paying (409), and are cleaned up as soon as the site wakes.
- Payments are the sandbox gateway (no real money); the demo shows a banner.
- No backups and no SLA on the free plan; inactive free services are archived after 6 months.
