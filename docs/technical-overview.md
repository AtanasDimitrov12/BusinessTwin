# Technical overview: architecture, deployment, CI/CD, testing, security and performance

Source material for project documents and C4 diagrams. State of branch `quality-security-testing` at commit `553564f` (1 Dec 2026), whose CI run passed every job. More detail: [architecture.md](architecture.md), [deployment.md](deployment.md), [security.md](security.md), [testing.md](testing.md), [monitoring.md](monitoring.md).

---

## 1. Timeline of the engineering work

| Date | What | Commit / PR |
|---|---|---|
| 17 Oct 2026 | Web PoC started: scenario engine with reference tests, API, EF Core schema, Docker Compose, CI (build + engine tests) | — |
| 15 Nov 2026 | Edit conflicts (optimistic concurrency), server-side sessions, API tests over HTTP | — |
| 21 Nov 2026 | Change password, account deletion | `7a6955d` |
| 30 Nov 2026 | Hosting prepared and deployed: Vercel (web), Render (API, Frankfurt), Neon (PostgreSQL, Frankfurt). Data Protection keys in the database, forwarded headers, liveness endpoint, Neon URL support | PR #5, #6 |
| 1 Dec 2026 | Quality pass: security hardening, observability, every test type in CI, bugs found by the new tests fixed | `71775de` … `553564f` |

---

## 2. Architecture (input for C4 diagrams)

### 2.1 Level 1: System context

**People**
- **Salon owner** (primary user): enters today's monthly figures, tests decisions (hire, price, marketing), compares plans. Uses a phone and a laptop.
- **Adviser** (accountant or coach): planned only. Today they look at a plan in the owner's session; no separate role exists.
- **Developer** (Krasi): pushes code, receives CI results and monitor alerts.

**Software system:** **Business Twin**, a decision simulator that shows month-by-month sales, costs, result, cash and staff capacity in a pessimistic, expected and optimistic case.

**External systems**

| System | Relationship |
|---|---|
| GitHub | Source code, CI (GitHub Actions), code scanning, Dependabot, hourly production monitor |
| Vercel | Hosts and serves the web app; proxies `/api` to the API |
| Render | Builds and runs the API container |
| Neon | Managed PostgreSQL (stores inputs only) |
| Grafana Cloud or another OTLP backend | Optional: receives traces, metrics and logs |

There is no email service, payment provider, or bank, booking or accounting integration (out of scope).

### 2.2 Level 2: Containers

| Container | Technology | Responsibility | Runs on |
|---|---|---|---|
| **Web app (SPA)** | React 19, TypeScript 6, Vite 8, TanStack Query 5, React Hook Form + Zod, Recharts 3, Tailwind 4 | All screens; formats the decimal strings the API returns; never calculates money | Static files on Vercel's CDN |
| **Edge proxy** | Vercel rewrites (`web/vercel.json`) | Serves the SPA with security headers; forwards `/api/*` to the API, so the browser only talks to one origin | Vercel |
| **API** | ASP.NET Core Web API, .NET 10, C#, EF Core 10, ASP.NET Core Identity | Auth and sessions, validation, owner isolation, persistence, maps requests to the engine and results back | Docker container on Render (Frankfurt, free plan) |
| **Scenario engine** | C# class library, no dependencies | All calculations (three cases + baseline, drivers). Pure and deterministic | Inside the API process (a library, so a **component** in C4 terms, not a container; often drawn inside the API container) |
| **Database** | PostgreSQL 18 (Neon serverless) | Users, sessions, business, baseline, scenarios, changes, estimates, Data Protection keys. Inputs only; results are always recalculated | Neon, AWS eu-central-1 (Frankfurt) |

**Relationships (for the arrows)**
- Owner → Web app: HTTPS, in a browser.
- Web app → Edge proxy → API: HTTPS + JSON (REST), session cookie `__Host-bt_session`, money as decimal strings.
- API → Database: TLS (`SSL Mode=Require`, channel binding), Npgsql/EF Core, pool of at most 20 connections.
- API → OTLP backend (optional): OTLP over HTTPS.
- GitHub → Render / Vercel: push triggers a build and deploy (Git integration).
- GitHub Actions → production: hourly HTTP health checks; optional redeploy through a Render deploy hook.

### 2.3 Level 3: Components of the API

Request pipeline, in order (`api/BusinessTwin.Api/Program.cs`):

1. `UseForwardedHeaders`: trusts `X-Forwarded-Proto` from Render's proxy.
2. `UseRequestTiming` (`Infrastructure/Observability.cs`): `Server-Timing` header, one log line per request, slow-request warning.
3. `UseExceptionHandler` + problem details (`InvalidScenarioHandler`, `EditConflict.Handler`).
4. HSTS + HTTPS redirection (production only).
5. `UseRequestGuards` (`Infrastructure/RequestGuards.cs`): security headers, 64 KB body cap, `Sec-Fetch-Site` cross-site guard, disabled Identity endpoints, cookie-only sign-in.
6. CORS (only when `Cors:AllowedOrigins` is set; unused in production thanks to the proxy).
7. Authentication: Identity cookie, tickets stored server-side by `SessionStore`.
8. `UseRateLimiter` (`Infrastructure/RateLimits.cs`): global per owner or IP, plus a strict "auth" policy.
9. Authorization, then the endpoints.

| Component | Files | Responsibility |
|---|---|---|
| Auth endpoints | `MapIdentityApi` (register, login, manage/info) + `Program.cs` (logout, delete account) + `Controllers/PasswordController.cs` | Sign-up, sign-in (cookie only), sign-out, password change, account deletion with password |
| Sessions | `Controllers/SessionsController.cs`, `Infrastructure/SessionStore.cs` (`ITicketStore`) | Server-side sessions in `user_sessions`: list devices, sign one out, sign out others |
| User manager | `Infrastructure/AppUserManager.cs` | A password change ends the other sessions; a reset ends all of them |
| Business & baseline | `Controllers/BusinessController.cs`, `Controllers/BaselineController.cs` | CRUD of the one business and its baseline; baseline summary through the engine |
| Scenarios | `Controllers/ScenariosController.cs` | Plan CRUD, `GET /results?months=N`, live `POST /simulate` (nothing stored) |
| Ownership guard | `Data/OwnerScope.cs` | Every owner query pre-filtered by the signed-in user; another owner's id gives 404 |
| Concurrency | `Data/IVersioned.cs`, `Infrastructure/EditConflict.cs` | Version tokens on business, baseline, scenario; 409 `edit-conflict` |
| Contracts & mapping | `Contracts/*.cs`, `Infrastructure/DecimalJson.cs` | DTOs, validation, entity ↔ engine mapping, results with every derived figure, decimals as JSON strings |
| Persistence | `Data/AppDbContext.cs`, `Data/Entities.cs`, `Data/Migrations/*` | EF Core model (snake_case, `numeric`, `jsonb`), 4 migrations |
| Database connection | `Infrastructure/DatabaseConnection.cs` | Reads `ConnectionStrings:Default` or Neon's `DATABASE_URL(_UNPOOLED)`; enforces TLS; caps the pool at 20 |
| Security guards | `Infrastructure/RequestGuards.cs`, `Infrastructure/RateLimits.cs` | Headers, CSRF guard, size cap, disabled endpoints, rate limits |
| Observability | `Infrastructure/Observability.cs` | Timing, slow-SQL interceptor, engine-duration metric, optional OpenTelemetry |
| Health | `Program.cs` | `/api/health` (database round trip, `databaseMs`) and `/api/health/live` (no database) |

**Scenario engine components** (`api/BusinessTwin.Engine`)

| Component | Responsibility |
|---|---|
| `ScenarioEngine` | Entry point: validates the input, runs the baseline and the three cases, asks for driver explanations |
| `CaseBuilder` | Resolves each month's plan for one case (active changes, estimate per case, latest price change) |
| `DemandModel` | Visits wanted: baseline + new customers of hires (ramp-up) + marketing + price effect |
| `CapacityModel` | Visits possible: staff hours ÷ service time |
| `MoneyModel` | Served = min(demand, capacity); revenue, variable costs, contribution, fixed costs, result |
| `CashFlowSimulator` | Month by month, carries cash forward, flags every month below zero |
| `DriverExplainer` | Splits the difference from the baseline into extra visits, price, wages, marketing; break-even month and visits |
| `Inputs.cs` / `Results.cs` | Records: `Baseline`, `HireChange`, `PriceChange`, `MarketingChange`, `Estimate`, `MonthResult`, `CaseResult`, `Drivers` |

**Web app components** (`web/src`)

| Component | Files | Responsibility |
|---|---|---|
| Routing & guards | `App.tsx` | Public `/`, `/login`, `/register`; `/app/*` behind `RequireAuth` and `RequireBaseline`; lazy-loaded owner area |
| API client | `api/client.ts`, `api/schema.d.ts` (generated) | Typed `openapi-fetch` client, error mapping, retry policy |
| Feature hooks | `features/*/*.ts` (`auth`, `business`, `baseline`, `scenarios`) | TanStack Query queries and mutations per resource |
| Screens | `pages/LandingPage.tsx`, `pages/AuthPage.tsx`, `features/baseline/SetupWizard.tsx`, `BaselinePage.tsx`, `features/scenarios/ScenarioBuilder.tsx`, `OutcomePage.tsx`, `PlansPage.tsx`, `features/assumptions/AssumptionsPage.tsx` | Landing, sign-in, 5-step setup, dashboard, decision builder, outcome, comparison, assumptions |
| Shell & dialogs | `components/AppShell.tsx`, `DevicesMenu.tsx`, `ChangePasswordDialog.tsx`, `DeleteAccountDialog.tsx`, `ErrorBoundary.tsx` | Sidebar, devices, password, account deletion, crash fallback |
| Charts | `components/charts/*` | Plume (three cases), cash, waterfall, demand vs capacity |
| UI kit | `components/ui/*`, `index.css` | Buttons, fields, badges, tooltips, design tokens |
| Display logic | `lib/format.ts`, `lib/numberInput.ts`, `lib/passwordRules.ts` | Decimal-string formatting and comparison (no float money), input parsing, password rules |

### 2.4 Level 4: Code and data

**Repository layout**

```
api/
  BusinessTwin.slnx
  BusinessTwin.Api/          24 C# files, ~2,100 lines (+ 4 migrations)
  BusinessTwin.Engine/        9 C# files, ~380 lines
  BusinessTwin.Engine.Tests/  4 files, ~690 lines + stryker-config.json
  BusinessTwin.Api.Tests/    12 files, ~1,500 lines
  db/least-privilege.sql     optional restricted DB role
  openapi/openapi.json       API contract (generated on build, paths sorted)
  Dockerfile
web/
  src/                       50 source files, ~6,100 lines; 6 unit-test files
  e2e/                       Playwright specs + fixtures (6 files)
  vercel.json                rewrites + security headers
  playwright.config.ts, lighthouserc.cjs, vite.config.ts
perf/load-test.js            k6 load test
.github/workflows/           ci.yml, codeql.yml, monitor.yml; dependabot.yml
render.yaml                  Render Blueprint
neon.ts, package.json        Neon project config
docker-compose.yml           local API + PostgreSQL
docs/                        architecture, calculation model, process, UX, deployment, security, testing, monitoring
```

**Data model** (PostgreSQL, snake_case; every foreign key cascades on delete)

```mermaid
erDiagram
    users ||--o{ user_sessions : "signed in on"
    users ||--o| businesses : "owns (1)"
    businesses ||--o| baselines : "has (1)"
    baselines ||--o{ scenarios : "plans"
    scenarios ||--o{ changes : "contains"
    changes ||--o{ estimates : "uncertain values"
    users { string id PK }
    user_sessions { guid id PK  string key UK  string device  bytes ticket  timestamptz expires_at }
    businesses { guid id PK  string owner_id FK  string name  int staff_count  int version }
    baselines { guid id PK  guid business_id FK  numeric visits_per_month  numeric average_price  numeric cash_on_hand  jsonb input_sources  int version }
    scenarios { guid id PK  guid baseline_id FK  string name  int horizon_months  string status  int version }
    changes { guid id PK  guid scenario_id FK  string type  int start_month  jsonb parameters }
    estimates { guid id PK  guid change_id FK  string field  numeric pessimistic  numeric expected  numeric optimistic }
    data_protection_keys { int id PK  string xml }
```

Also present: the Identity tables (`roles`, `user_claims`, `user_logins`, `user_roles`, `user_tokens`, `role_claims`) and `__EFMigrationsHistory`. Migrations: `InitialSchema` (17 Oct), `EditVersions` and `UserSessions` (15 Nov), `DataProtectionKeys` (30 Nov).

**Key flow: live preview** (typical sequence diagram)

```mermaid
sequenceDiagram
    actor Owner
    participant SPA as Web app
    participant V as Vercel (rewrite)
    participant API as API (Render)
    participant DB as PostgreSQL (Neon)
    Owner->>SPA: types an estimate
    SPA->>SPA: debounce ~450 ms
    SPA->>V: POST /api/scenarios/simulate (cookie)
    V->>API: forward
    API->>DB: session lookup (user_sessions)
    API->>API: guards, rate limit, validation
    API->>DB: load owner's baseline (OwnerScope)
    API->>API: ScenarioEngine.Simulate (3 cases + baseline)
    API-->>SPA: results as decimal strings (Server-Timing header)
    SPA-->>Owner: charts and cash warning update
```

### 2.5 Mermaid C4 starting points

Mermaid's C4 syntax is still marked experimental, so treat these as drafts for draw.io, Structurizr or your own tool.

```mermaid
C4Context
    title Business Twin: system context
    Person(owner, "Salon owner", "Tests decisions before making them")
    Person_Ext(adviser, "Adviser", "Planned: reads a shared plan")
    System(bt, "Business Twin", "Decision simulator: three cases, month by month")
    System_Ext(github, "GitHub", "Code, CI/CD, monitor")
    System_Ext(hosting, "Vercel / Render / Neon", "Hosting (EU)")
    System_Ext(otlp, "OTLP backend", "Optional observability")
    Rel(owner, bt, "Uses", "HTTPS")
    Rel(adviser, bt, "Views plans with the owner")
    Rel(github, hosting, "Deploys on push")
    Rel(bt, otlp, "Traces, metrics, logs", "OTLP")
```

```mermaid
C4Container
    title Business Twin: containers
    Person(owner, "Salon owner")
    System_Boundary(bt, "Business Twin") {
        Container(spa, "Web app", "React, TypeScript, Vite", "Screens; formats results, never calculates money")
        Container(edge, "Edge proxy", "Vercel rewrites", "Serves the SPA with security headers, forwards /api")
        Container(api, "API", "ASP.NET Core, .NET 10", "Auth, validation, owner isolation, persistence")
        Container(engine, "Scenario engine", "C# library in the API", "All calculations")
        ContainerDb(db, "Database", "PostgreSQL 18 on Neon", "Inputs only")
    }
    Rel(owner, spa, "Uses", "HTTPS")
    Rel(spa, edge, "API calls", "HTTPS, JSON, cookie")
    Rel(edge, api, "Forwards /api/*", "HTTPS")
    Rel(api, engine, "Simulate", "in-process")
    Rel(api, db, "Reads/writes", "TLS, EF Core")
```

---

## 3. Deployment

### 3.1 Topology

| Part | Provider (plan) | Region | Config in repo | Build / run |
|---|---|---|---|---|
| Web app | Vercel (Hobby) | Global CDN | `web/vercel.json` | `npm run build` → `dist/`; root directory `web` |
| API | Render (free web service) | Frankfurt | `render.yaml`, `api/Dockerfile` | Multi-stage Docker build (SDK → ASP.NET runtime, non-root user), port 8080 |
| Database | Neon (Free) | AWS eu-central-1 (Frankfurt) | `neon.ts`, `.neon` (git-ignored) | Project `BusinessTwin`, Postgres 18, branch `production` |

```mermaid
flowchart LR
    U[Owner's browser] -- HTTPS --> V[Vercel CDN + rewrite<br/>static SPA, security headers]
    V -- "/api/* HTTPS" --> R[Render, Frankfurt<br/>Docker: ASP.NET Core API]
    R -- "TLS, pool ≤ 20" --> N[(Neon, Frankfurt<br/>PostgreSQL 18)]
    G[GitHub] -- push --> V
    G -- "push api/**" --> R
    M[GitHub Actions monitor<br/>hourly] -- health checks --> V
    M -. "deploy hook (optional)" .-> R
```

**Why this setup:**
- Same-origin through the Vercel proxy keeps the `SameSite=Strict` cookie first-party, with no CORS needed.
- Render runs the existing Dockerfile unchanged.
- Render's free PostgreSQL is deleted after 30 days (Render, 2024). Neon's free plan doesn't expire (Neon, n.d.-a).
- API and database are in the EU, as GDPR requires.

### 3.2 How a deploy happens (CD)

1. A push to the tracked branch.
2. **Vercel** builds and publishes the web app. Other branches get preview URLs.
3. **Render** builds the Docker image when files under `api/**` changed (`buildFilter`). It starts the container and applies EF Core migrations on start-up (`Database__MigrateOnStartup=true`). The new instance replaces the old one once its health check (`/api/health/live`) answers.

Note for the document: deploys run through the providers' Git integrations, in parallel with GitHub Actions. CI does **not** gate them yet. A possible improvement is to deploy only after CI passes: Render offers an auto-deploy setting that waits for checks, worth confirming in its dashboard, and Vercel can wait for GitHub checks.

### 3.3 Configuration and secrets

| Name | Where | Purpose |
|---|---|---|
| `DATABASE_URL_UNPOOLED` | Render (secret) | Neon's direct URL; the API converts it and enforces TLS |
| `ASPNETCORE_ENVIRONMENT=Production`, `PORT=8080`, `Database__MigrateOnStartup=true` | `render.yaml` | Runtime settings |
| `RateLimiting__AuthPerMinute` (10), `RateLimiting__ApiPerMinute` (300) | optional | Rate limits |
| `Monitoring__SlowRequestMs` (1000), `Monitoring__SlowQueryMs` (250) | optional | Slow-request and slow-SQL thresholds |
| `OTEL_EXPORTER_OTLP_ENDPOINT` (+ headers) | optional | Telemetry export |
| `PRODUCTION_URL` (variable), `RENDER_DEPLOY_HOOK` (secret) | GitHub repository | Production monitor and self-healing restart |
| `POSTGRES_PASSWORD` | local `.env` (git-ignored) | Docker Compose |

No secrets are in the repository. gitleaks scans the whole history on every push.

### 3.4 Changes made for hosting (30 Nov – 1 Dec)

| Change | Why |
|---|---|
| Data Protection keys stored in PostgreSQL (`data_protection_keys`) | Free containers restart often; with keys held in memory every restart would sign everyone out |
| `X-Forwarded-Proto` trusted | TLS ends at Render's proxy; without it, HTTPS redirection loops |
| `/api/health/live` without a database query | Render's frequent health checks must not keep Neon awake and use up its compute hours |
| Neon URL read as is, quotes and spaces tolerated, error message without the value | The first Render deploy crashed on a quoted URL; the message must not leak the password |
| Connection pool capped at 20 | A burst of requests exhausted PostgreSQL's connections and returned 500s (found by the CI concurrency test) |
| Health check reports `databaseMs` | Database latency visible to the monitor |

### 3.5 Free-tier limits

- Render sleeps after about 15 idle minutes, and a cold start takes up to about a minute (Render, n.d.-a).
- Neon's free plan: 100 CU-hours per month and 1 GB storage (Neon, n.d.-a).
- There are no backups on the free plans.
- Requests pass through Vercel's edge, so production use needs data processing agreements.

---

## 4. CI/CD pipeline

### 4.1 Workflows

| Workflow | Trigger | Purpose |
|---|---|---|
| `.github/workflows/ci.yml` | Every push and pull request (concurrent runs of the same ref are cancelled) | Build, all test types, security scans: 8 jobs |
| `.github/workflows/codeql.yml` | Push to `main`, pull requests, weekly (Mon 04:23) | Static security analysis (SAST) of C# and TypeScript, `security-extended` queries |
| `.github/workflows/monitor.yml` | Hourly (minute 7) and manual | Synthetic production monitoring with self-healing restart |
| `.github/dependabot.yml` | Weekly | Update pull requests for NuGet, npm, GitHub Actions and Docker |

### 4.2 Jobs in `ci.yml` (run `553564f`: total 5 min 51 s, 7 artifacts, all green)

| Job | Needs | Duration | What it does | Gate (fails the build when…) |
|---|---|---|---|---|
| **API: build, unit + integration (SQLite), contract** | — | 1 m 13 s | Release build; engine + API tests; OpenAPI drift check; pending-migration check; vulnerable NuGet packages | Any test fails; `openapi.json` differs from the build; a model change lacks a migration; a known vulnerable package |
| **API: integration on PostgreSQL** | — | 1 m 1 s | The full API suite against a PostgreSQL 18 service container, each test class on a fresh database built by the real migrations | Any test fails, including 100 concurrent previews |
| **Engine: mutation testing** | — | 5 m 47 s | Stryker.NET mutates the engine and runs the engine tests against each mutant | Mutation score below 90% |
| **Security: no secrets committed** | — | 17 s | gitleaks over the full git history (`.gitleaks.toml` allowlists only the fictional test values) | A secret is found |
| **Web: types, lint, unit tests, build, audit** | API | 36 s | `npm ci`; regenerate TypeScript types and compare; oxlint; Vitest with coverage; production build; `npm audit` | Types drift; lint error; failing test; coverage below 90% lines / 85% branches; high-severity advisory |
| **End-to-end: Playwright** | API, Web | 1 m 45 s | PostgreSQL ← API ← built web app (`vite preview` with production headers) in Chromium, desktop + mobile, including axe | Any scenario fails, a JS error or CSP violation occurs, or a serious/critical accessibility violation |
| **Performance: k6 + Lighthouse** | API, Web | 3 m 29 s | API in Release on PostgreSQL; k6 load test; Lighthouse CI on the built web app | k6 thresholds (errors < 1%, checks > 99%, p95 budgets) or Lighthouse budgets |
| **Security: OWASP ZAP baseline** | API, Web | 1 m 49 s | Passive DAST scan of the running app | Report only (`continue-on-error`): findings need human triage |

**Artifacts per run:** API test results (`.trx`), mutation report (HTML), web coverage, Playwright report (traces and screenshots on failure), performance reports (Lighthouse + API log with slow-request and slow-SQL lines), ZAP report.

### 4.3 Problems fixed while bringing the pipeline to green

| Symptom in CI | Cause | Fix |
|---|---|---|
| API job: OpenAPI drift | Endpoint order in `openapi.json` differed between machines | Document transformer sorts paths alphabetically |
| PostgreSQL job: 2 of 100 concurrent previews → 500 | Connection pool (default 100) above PostgreSQL's 100-connection limit; reproduced locally with `max_connections=30` (37/100 failed) | Pool capped at 20 (production and tests); test reports the error body |
| Performance job: 94% failed requests | k6 empties cookies every iteration by default, so every iteration after the first was signed out (401) | `noCookiesReset: true`; checks log the first unexpected status |

---

## 5. Tests

### 5.1 Inventory (counts are executed test cases; theories expand)

| Level | Tool | Files | Cases | Notes |
|---|---|---|---|---|
| Engine unit (hand-worked) | xUnit | `ReferenceCaseTests.cs` (14), `EngineRuleTests.cs` (11 methods) | part of 48 | Formulas against worked examples; edge cases found by mutation testing |
| Engine property-based | xUnit + seeded generator | `PropertyTests.cs` | 13 properties × 2,000 random cases | Invariants that hold for any valid input |
| Engine performance | xUnit | `PerformanceTests.cs` | 2 | Largest plan median < 5 ms, p95 < 10 ms; linear in horizon |
| **Engine total** | | 4 files | **48** | Mutation score **97.8%** |
| API integration | xUnit + `WebApplicationFactory` | 11 test files | **107** | Run on SQLite and on PostgreSQL 18 |
| — authorisation | | `AuthRequiredTests.cs` | 2 | Every mapped endpoint tried anonymously (discovered at run time) |
| — ownership | | `OwnershipTests.cs` | 5 | Another owner can't read, change, run, delete or list |
| — validation | | `ValidationTests.cs` | 34 | 16 broken plans, 7 broken baselines, periods, malformed JSON, media type, names, business |
| — hardening | | `HardeningTests.cs` | 19 + 2 | Headers, cookie flags, replay after sign-out, no bearer tokens, disabled endpoints, CSRF guard, size cap, lockout, deletion cascade, no leaks; rate limits |
| — sessions, passwords, conflicts | | `SessionTests.cs`, `PasswordTests.cs`, `EditConflictTests.cs` | 12, 8, 7 | Devices, sign-out, password change and reset, lockout, two-device edits |
| — results & money | | `ResultsTests.cs` | 6 | Hand-worked summary, exact cents, preview = saved, shorter period, shortfall flags, case order |
| — configuration | | `DatabaseConnectionTests.cs` | 9 | Neon URL parsing, quotes, pool cap, no password in errors |
| — performance | | `PerformanceTests.cs` | 3 | Preview p95 < 150 ms; 100 concurrent previews < 5 s (PostgreSQL only); everyday GETs p95 < 100 ms |
| Contract | OpenAPI + openapi-typescript | CI steps | — | Browser types = API contract; migrations complete |
| Frontend unit | Vitest + Testing Library | 6 files | **101** | 99.4% statements, 96.4% branches of the logic modules |
| End-to-end | Playwright | 5 specs + fixtures | **17** (15 desktop + 2 mobile) | Journey, auth, account, two devices, security headers and CSP |
| Accessibility | axe-core (in e2e), Lighthouse | `accessibility.spec.ts` | 2 (covers 9 pages) | WCAG 2.1 A/AA |
| Load | k6 | `perf/load-test.js` | 1 scenario | 20 owners, 90 s |
| Page speed | Lighthouse CI | `lighthouserc.cjs` | 2 pages × 3 runs | Mobile, throttled |
| Security | CodeQL, gitleaks, ZAP | workflows | — | SAST, secrets, DAST |
| Production | GitHub Actions | `monitor.yml` | hourly | Availability, speed, headers |

### 5.2 Evidence that the tests catch mistakes

- **Mutation testing:** 157 mutants were generated. 134 were killed and 1 timed out; 3 survived, and those can't change any result (equivalent mutants). The score rose from 85.5% to 97.8% after the gaps it revealed were tested.
- **Fault injection by hand:**
  - removing `[Authorize]` from the plans controller fails 3 tests;
  - removing the owner filter fails 22;
  - disabling the cross-site guard fails 2.
- **Defects found by the new tests (all fixed):**
  1. a missing JSON field was saved as 0;
  2. "Continue" on the last input step of the setup wizard submitted it, skipping the review;
  3. after sign-in the app forgot the page you came from;
  4. four contrast failures against WCAG AA;
  5. the sign-in page waited for the auth check before painting (LCP 3.3 s → 0.75 s);
  6. untested engine paths, such as capacity with non-hour service times;
  7. connection exhaustion under concurrent load.

### 5.3 How to run each type locally

Commands are in [testing.md](testing.md#running-the-tests).

---

## 6. Security (changes and controls)

Full mapping to the OWASP Top 10:2025 with the proving test per control: [security.md](security.md).

### 6.1 Changes made on 1 Dec 2026

| Area | Change |
|---|---|
| Authentication | Explicit lockout (5 failed attempts, 15 min); sign-in, password change and account deletion all count; distinct messages for lockout and rate limit |
| Sessions | Cookie renamed `__Host-bt_session` (Secure, Path=/, no Domain, HttpOnly, SameSite=Strict); sign-in issues cookies only, never bearer tokens |
| Attack surface | Identity endpoints the app doesn't use (refresh, confirm email, resend confirmation, forgot/reset password, 2FA, built-in manage/info POST) answer 404 and are hidden from the OpenAPI contract |
| Rate limiting | ASP.NET Core rate limiter: 10/min per client on register, login, password change, account deletion; 300/min per owner on the API; health checks exempt; 429 with `Retry-After` |
| CSRF | `Sec-Fetch-Site` guard refuses state-changing requests from other sites (on top of SameSite=Strict) |
| Headers (API) | `nosniff`, `X-Frame-Options: DENY`, CSP `default-src 'none'; frame-ancestors 'none'`, `Referrer-Policy: no-referrer`, CORP `same-origin`, `Permissions-Policy`, `Cache-Control: no-store`; Kestrel `Server` header removed |
| Headers (web) | Strict CSP (`script-src 'self'`, `connect-src 'self'`, `frame-ancestors 'none'`, `object-src 'none'`), HSTS (2 years), `nosniff`, `X-Frame-Options`, `Referrer-Policy`, `Permissions-Policy`, COOP; long-term caching of hashed assets |
| Input | 64 KB request cap; missing or null required JSON fields rejected; existing range and ordering validation |
| Destructive actions | Deleting the account requires the password (dialog replaces `window.confirm`) |
| Database | TLS required with channel binding; pool cap; retries for transient errors; command timeout 15 s; optional least-privilege role (`api/db/least-privilege.sql`, verified on PostgreSQL 18: no CREATE, ALTER or DROP, 15 s statement timeout) |
| Supply chain | React Router upgraded to 7.18.7 (two high-severity advisories); CI fails on vulnerable packages; Dependabot; CodeQL; gitleaks |
| Errors | Problem details without internals (tested); an error boundary in the browser |

---

## 7. Performance and monitoring

### 7.1 Measured results

| Measurement | Result | Budget | Source |
|---|---|---|---|
| Lighthouse, landing page (mobile, throttled) | Performance 98, Accessibility 100, Best Practices 96, SEO 92; FCP 0.75 s, LCP 0.75 s, TBT 177 ms, CLS 0.035 | ≥ 85 / 95 / 90 / 90; LCP < 3.5 s | Local run, 1 Dec 2026 |
| Lighthouse, sign-in page | Performance 99 (was 92), LCP 0.75 s (was 3.3 s) | same | Local run, before and after the fix |
| Engine, largest plan (36 months, 10 changes) | under budget in CI | median < 5 ms, p95 < 10 ms | `Engine.Tests/PerformanceTests` |
| API preview, largest plan | under budget in CI | p95 < 150 ms | `Api.Tests/PerformanceTests` |
| 100 concurrent previews (PostgreSQL) | under budget in CI | < 5 s total, no errors | same |
| k6: 20 owners for 60 s | passed in CI | errors < 1%, p95 < 400 ms (preview, results), < 250 ms (summary, plans) | job "Performance", run `553564f` (exact figures in the job log) |

### 7.2 Monitoring and self-healing (details in [monitoring.md](monitoring.md))

- **Always on:**
  - a `Server-Timing` header on every response;
  - a structured log line per request (route template, status, duration; no personal data);
  - warnings above 1 s per request and 250 ms per SQL command;
  - the metric `businesstwin.simulation.duration`.
- **Optional:** OpenTelemetry export (traces including SQL, metrics, logs) to any OTLP backend.
- **Production monitor (hourly):**
  - wakes the API;
  - checks the web app, liveness and database health against time budgets, and that the security headers are served;
  - writes a summary table;
  - on failure, redeploys the API through the Render deploy hook and re-checks; otherwise GitHub emails the owner.
- **Self-healing:**
  - Render restarts an instance that fails its health check;
  - EF Core retries transient database errors three times;
  - the browser retries failed reads (network, 5xx, 429) with exponential backoff and never retries saves;
  - rate limits stop one client degrading service for others;
  - the error boundary replaces a blank page.

---

## 8. Files added or changed in the quality pass

| Area | Added | Changed |
|---|---|---|
| API | `Infrastructure/RateLimits.cs`, `RequestGuards.cs`, `Observability.cs`, `api/db/least-privilege.sql` | `Program.cs`, `Data/AppDbContext.cs`, `Controllers/PasswordController.cs`, `ScenariosController.cs`, `Infrastructure/DatabaseConnection.cs`, `BusinessTwin.Api.csproj` (OpenTelemetry), `openapi/openapi.json` |
| API tests | `AuthRequiredTests`, `OwnershipTests`, `ValidationTests`, `ResultsTests`, `HardeningTests` (+ `RateLimitTests`), `PerformanceTests`, `TestData` | `ApiFactory` (PostgreSQL mode, settings, `PostgresFact`), `PasswordTests`, `SessionTests`, `DatabaseConnectionTests` |
| Engine tests | `PropertyTests`, `EngineRuleTests`, `PerformanceTests`, `stryker-config.json` | — |
| Web | `components/DeleteAccountDialog.tsx`, `ErrorBoundary.tsx`, 6 `*.test.ts`, `src/test/setup.ts`, `e2e/*`, `playwright.config.ts`, `lighthouserc.cjs` | `vercel.json` (headers), `vite.config.ts` (preview headers, Vitest), `App.tsx`, `main.tsx`, `api/client.ts`, `features/auth/auth.ts`, `AppShell.tsx`, `SetupWizard.tsx`, `index.css`, `LandingPage.tsx`, `package.json` |
| Pipeline | `codeql.yml`, `monitor.yml`, `dependabot.yml`, `.gitleaks.toml`, `perf/load-test.js` | `ci.yml` (1 → 8 jobs), `.gitignore` |
| Docs | `security.md`, `testing.md`, `monitoring.md`, this file | `architecture.md`, `deployment.md`, `README.md`, `CLAUDE.md`, `PROJECT_STATE.md` |

---

## References

Microsoft. (n.d.). *Rate limiting middleware in ASP.NET Core*. Microsoft Learn. Retrieved December 1, 2026, from https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit

Neon. (n.d.-a). *Free plan limits and quotas*. Retrieved December 1, 2026, from https://neon.com/faqs/free-plan-limits-and-quotas

OWASP Foundation. (2025). *OWASP Top 10:2025*. https://owasp.org/Top10/

Render. (2024, May 20). *Free PostgreSQL instances now expire after 30 days (previously 90)*. https://render.com/changelog/free-postgresql-instances-now-expire-after-30-days-previously-90

Render. (n.d.-a). *Deploy for free*. Render Docs. Retrieved December 1, 2026, from https://render.com/docs/free

Simon Brown. (n.d.). *The C4 model for visualising software architecture*. Retrieved December 1, 2026, from https://c4model.com/

Stryker Mutator. (n.d.). *What is mutation testing?* Retrieved December 1, 2026, from https://stryker-mutator.io/docs/
