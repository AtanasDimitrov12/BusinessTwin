# Deployment (free hosting for testing)

How the PoC is hosted online for usability tests and assessment. Everything runs on free plans in or near the EU.

## Setup

| Part | Host | Region | Why |
|---|---|---|---|
| Web app (React SPA) | **Vercel** (Hobby) | Global edge | Static hosting from `web/`, builds on every push. A rewrite proxies `/api/*` to the API, so the browser only talks to one origin |
| API (.NET 10, Docker) | **Render** (free web service) | Frankfurt | Builds `api/Dockerfile` as is. Free instances sleep after about 15 minutes without traffic (Render, n.d.) |
| Database (PostgreSQL) | **Neon** (Free plan) | AWS eu-central-1 (Frankfurt) | Does not expire. The Free plan includes 100 CU-hours of compute per project per month and 1 GB storage, and compute pauses when idle (Neon, n.d.) |

Render's own free PostgreSQL is not used because it expires 30 days after creation and is then deleted (Render, 2024). That is too short for a semester.

```
Browser ──https──> Vercel (web app, /api/* rewrite) ──https──> Render (API, Frankfurt) ──TLS──> Neon (PostgreSQL, Frankfurt)
```

**Why the proxy:** the session cookie is `SameSite=Strict` and HttpOnly. Because Vercel forwards `/api` (Vercel, n.d.), the cookie stays first-party on the web app's domain and no CORS is needed. This works the same way as the Vite proxy in development.

**Privacy:** API and database run in Frankfurt. Requests pass through Vercel's edge network. For testing with fictional or anonymised salon data this is acceptable. A production launch would need data processing agreements with each provider.

## What the code does for hosting

| Concern | Where | Why |
|---|---|---|
| Cookie encryption keys stored in the database (`data_protection_keys`) | `Program.cs`, `AppDbContext` | Free containers restart often. With keys held only in memory, every restart would sign everyone out (Microsoft, n.d.-a) |
| `X-Forwarded-Proto` trusted | `Program.cs` (`UseForwardedHeaders`) | TLS ends at Render's proxy. Without this the app sees HTTP, and HTTPS redirection would loop (Microsoft, n.d.-b) |
| `GET /api/health/live` (no database query) | `Program.cs` | Used for Render's health check and uptime pings. `/api/health` queries the database, so frequent checks against it would keep Neon awake and use up its compute hours |
| Migrations on start-up (`Database__MigrateOnStartup=true`) | `render.yaml` | A single instance, so no race between instances. Fine for the PoC. A production setup would run migrations as a separate deploy step |
| Render Blueprint | `render.yaml` | Service, region, health check and environment variables as code |
| Vercel config | `web/vercel.json` | Vite build, `/api` proxy, SPA fallback to `index.html` for deep links such as `/app/plans/…` |

## Step by step

### 1. Database on Neon

The project exists: **BusinessTwin** (`square-math-79048413`), region `aws-eu-central-1`, Postgres 18, branch `production`. The repo is linked to it through `neon.ts` and a git-ignored `.neon` file.

1. `npm i -g neon`, then `neon login` (browser sign-in).
2. `neon deploy` applies `neon.ts` to the branch and pulls its variables into the git-ignored `.env`: `DATABASE_URL` (pooled), `DATABASE_URL_UNPOOLED` (direct), `NEON_BRANCH`, `NEON_BRANCH_ID`. To refresh only the variables, run `neon env pull`.
3. The API reads Neon's URL as it is (`Infrastructure/DatabaseConnection.cs`). It prefers `DATABASE_URL_UNPOOLED`, because a direct connection suits EF Core migrations and one small instance, and it always requires TLS. `ConnectionStrings__Default` still wins when set, as with Docker Compose.
4. To run the API locally against Neon: `set -a && . ./.env && set +a && cd api && dotnet run --project BusinessTwin.Api`. Migrations apply on start in Development. This is the shared `production` branch, so use fictional data only. For experiments, create a separate branch with `neon checkout dev --create` (it expires after 7 days, per `neon.ts`).

Keep the URL private. Outside `.env` it goes only into Render's dashboard.

### 2. API on Render

1. Push the repository to GitHub.
2. In Render: **New → Blueprint**, pick the repository. Render reads `render.yaml`.
3. When asked for `DATABASE_URL_UNPOOLED`, paste the value from your `.env` **without the surrounding quotes**: it starts with `postgresql://`. The API also strips stray quotes and spaces, and a value that is still not a URL stops start-up with an error that names the setting, without showing the value.
4. Deploy. The first build takes a few minutes. On start-up the API applies all migrations to Neon.
5. Check `https://businesstwin-api.onrender.com/api/health` → `{"status":"ok","database":"up"}`.
   If Render gave the service another URL, change the destination in `web/vercel.json` to match.

### 3. Web app on Vercel

1. In Vercel: **Add New → Project**, import the repository.
2. Set **Root Directory** to `web`. The framework (Vite), build command and output come from `vercel.json`.
3. No environment variables are needed. Deploy.
4. Open the Vercel URL, register a test account, and run through set-up, a decision and a comparison.

### 4. Keep it awake (optional, recommended before a test session)

A sleeping Render instance takes up to about a minute to start, so the first page load after a quiet period is slow or can fail once. Either open `https://<your-app>.vercel.app/api/health/live` a few minutes before a test, or set a free uptime monitor (for example UptimeRobot or cron-job.org) to request that URL every 10 minutes. One always-on service fits inside Render's free monthly instance hours (Render, n.d.). The liveness URL does not wake Neon.

## Environment variables

| Name | Where | Value |
|---|---|---|
| `DATABASE_URL_UNPOOLED` | Render (secret), local `.env` | Neon's direct `postgresql://` URL (from `neon env pull`) |
| `DATABASE_URL` | local `.env` | Neon's pooled URL. Fallback only |
| `ASPNETCORE_ENVIRONMENT` | Render (`render.yaml`) | `Production` |
| `PORT` | Render (`render.yaml`) | `8080` |
| `Database__MigrateOnStartup` | Render (`render.yaml`) | `true` |

None are needed on Vercel. `Cors__AllowedOrigins__0` is only needed if the web app is ever served without the `/api` proxy.

## Hardening and monitoring (added 1 Dec 2026)

- **Security headers and CSP** come from `web/vercel.json` and need no setup. The hourly monitor checks that they are still served.
- **Session cookie renamed** to `__Host-bt_session` in production. Everyone signs in once more after this deploy.
- **Production monitor:** set the repository variable `PRODUCTION_URL`, and optionally the secret `RENDER_DEPLOY_HOOK` for automatic restarts. See [monitoring.md](monitoring.md).
- **Dashboards (optional):** set `OTEL_EXPORTER_OTLP_ENDPOINT` (and the headers your provider gives you) on Render to export traces, metrics and logs. See [monitoring.md](monitoring.md).
- **Least-privilege database role (optional):** `api/db/least-privilege.sql`. See [security.md](security.md#database).
- **Tuning by environment variable (defaults in brackets):** `RateLimiting__AuthPerMinute` (10), `RateLimiting__ApiPerMinute` (300), `Monitoring__SlowRequestMs` (1000), `Monitoring__SlowQueryMs` (250).

## Limits to keep in mind

- **Cold starts**: see step 4.
- **Neon storage**: 1 GB, far more than test data needs.
- **No backups** on the free plans. Export anything worth keeping.
- **Deploys**: Render redeploys on pushes that touch `api/**`, Vercel on every push. CI still runs on GitHub Actions.

## References

Microsoft. (n.d.-a). *Key storage providers in ASP.NET Core*. Microsoft Learn. Retrieved November 30, 2026, from https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/implementation/key-storage-providers

Microsoft. (n.d.-b). *Configure ASP.NET Core to work with proxy servers and load balancers*. Microsoft Learn. Retrieved November 30, 2026, from https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/proxy-load-balancer

Neon. (n.d.). *Free plan limits and quotas*. Retrieved November 30, 2026, from https://neon.com/faqs/free-plan-limits-and-quotas

Render. (2024, May 20). *Free PostgreSQL instances now expire after 30 days (previously 90)*. https://render.com/changelog/free-postgresql-instances-now-expire-after-30-days-previously-90

Render. (n.d.). *Deploy for free*. Render Docs. Retrieved November 30, 2026, from https://render.com/docs/free

Vercel. (n.d.). *Rewrites*. Vercel Docs. Retrieved November 30, 2026, from https://vercel.com/docs/rewrites
