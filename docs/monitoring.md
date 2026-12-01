# Monitoring, performance and self-healing

How the running app is measured, how slowness and outages are noticed, and what fixes itself.

## What is measured, always on

| Signal | Where | How to see it |
|---|---|---|
| Duration of every request | `Server-Timing: app;dur=…` header on every API response | Browser DevTools → Network → Timing |
| One log line per request | `HTTP GET /api/scenarios/{id:guid}/results → 200 in 12.3 ms`: route template, status, duration. No ids, bodies, emails or IPs | Render → service → Logs |
| Slow requests | Logged as warnings above 1,000 ms (`Monitoring__SlowRequestMs`) | Render logs, search `(slow)` |
| Slow SQL | Logged as warnings above 250 ms (`Monitoring__SlowQueryMs`), SQL text without parameter values | Render logs, search `Slow SQL` |
| Engine run time | Metric `businesstwin.simulation.duration` (ms) | OTLP export (below) |
| Database round trip | `GET /api/health` returns `databaseMs` | Uptime monitor summary |

## Optional: dashboards and traces (OpenTelemetry)

Set `OTEL_EXPORTER_OTLP_ENDPOINT` (plus `OTEL_EXPORTER_OTLP_HEADERS` and `OTEL_EXPORTER_OTLP_PROTOCOL` as the provider says) on Render, and the API exports traces (every request with its SQL), metrics (request rates and durations, .NET runtime, Npgsql, the engine metric) and logs over OTLP. Grafana Cloud's free tier accepts OTLP directly (Grafana Labs, n.d.). Without the variable nothing is exported and the packages cost nothing.

## Uptime and speed monitor (production)

`.github/workflows/monitor.yml` runs every hour on GitHub's runners:
1. Wake the API, which sleeps on Render's free plan, allowing up to two minutes.
2. Check the web app, `/api/health/live` and `/api/health` (database up) against time budgets. Results go into the run summary as a table.
3. Check that the security headers are still served.
4. On failure: if the `RENDER_DEPLOY_HOOK` secret is set, redeploy (restart) the API, wait, and check again. Otherwise fail the run, and GitHub emails you.

**Setup:** repository Settings → Secrets and variables → Actions:
- variable `PRODUCTION_URL` = your Vercel URL;
- optionally, secret `RENDER_DEPLOY_HOOK` = Render → service → Settings → Deploy Hook.

The check runs hourly rather than every few minutes on purpose. `/api/health` wakes Neon for about five minutes, and hourly uses about 15 of the 100 free compute hours per month. GitHub pauses scheduled workflows in a repository with no activity for 60 days.

## What fixes itself

| Problem | Automatic response |
|---|---|
| The API process crashes or hangs | Render's health check (`/api/health/live`) fails and Render restarts the instance |
| The monitor finds production unhealthy | Redeploy through the Render deploy hook, then re-check (when the hook is configured) |
| Neon drops a connection while scaling or waking | EF Core retries transient database errors up to 3 times (`EnableRetryOnFailure`) |
| A database command hangs | Command timeout of 15 s. With the least-privilege role, also a 15 s statement timeout on the server |
| The API is asleep or briefly down while a page loads | The web app retries reads on network errors, 5xx and 429, three times with backoff (1 s, 2 s, 4 s). Saves are never retried automatically, so nothing is applied twice |
| A screen crashes in the browser | An error boundary shows "Something went wrong on this screen" with Reload, instead of a blank page |
| A client floods the API | Rate limits answer 429 with `Retry-After`, so one client cannot slow down everyone else |

## Performance in CI

See [testing.md](testing.md): time budgets in the .NET suites, the k6 load test against the real stack, and Lighthouse budgets for page speed. A regression fails the build, so performance is tested on every push, not only measured.

## References

Grafana Labs. (n.d.). *Send data using OpenTelemetry Protocol (OTLP)*. Grafana Cloud documentation. Retrieved December 1, 2026, from https://grafana.com/docs/grafana-cloud/send-data/otlp/

Microsoft. (n.d.). *Connection resiliency*. Microsoft Learn (Entity Framework Core). Retrieved December 1, 2026, from https://learn.microsoft.com/en-us/ef/core/miscellaneous/connection-resiliency

Render. (n.d.). *Health checks*. Render Docs. Retrieved December 1, 2026, from https://render.com/docs/health-checks
