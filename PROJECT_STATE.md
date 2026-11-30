# Project state: Business Twin

Snapshot of what is built in this repository as of 29 Nov 2026 (branch `FE-improvements-and-Claude-skills`, last commit `7a6955d`). Everything here comes from the code. Anything inferred rather than read directly is marked **(assumed)**.

---

## 1. Overview

Business Twin is a web-based decision simulator for owners of small service businesses, starting with a hair salon or barbershop. The owner enters a monthly picture of the business as it is today (the *baseline*: visits, price, cost per service, staff hours, service time, wages, other fixed costs, cash). They then build a *plan* out of one or more changes (hire a worker, change the price, spend on marketing). The API's scenario engine runs that plan month by month in a pessimistic, expected and optimistic case and compares it with keeping things as they are. The app shows sales, costs, monthly result, cash (with every month below zero flagged), customer demand against staff capacity, and an explanation of why the result differs.

**User roles in the code**

| Role | In the code |
|---|---|
| Visitor (not signed in) | Public landing page with a pre-computed demo, plus sign-in and registration |
| Owner (signed in) | The only real role. One business per owner (unique index on `businesses.owner_id`). Every data query is filtered by owner (`OwnerScope`) |
| Adviser | **Not built.** Mentioned in `docs/architecture.md` as a planned read-only role. There is no role table usage, no sharing table and no role check |

ASP.NET Identity creates `roles` / `user_roles` tables, but the code never uses them.

---

## 2. Tech stack

| Layer | Technology |
|---|---|
| Frontend | React 19 + TypeScript 6, Vite 8 SPA, React Router 7, TanStack Query 5, React Hook Form 7 + Zod 4, Recharts 3 plus a custom D3 "plume" chart, Tailwind CSS 4 |
| Backend | ASP.NET Core Web API on .NET 10 (C#), controllers plus a few minimal-API endpoints |
| Calculation | `BusinessTwin.Engine`, a pure C# class library with no dependencies |
| Database | PostgreSQL (`postgres:18-alpine` in Compose), EF Core 10 with Npgsql, snake_case naming. Money is `numeric(14,2)`, quantities are `numeric(12,4)`, change parameters and source labels are `jsonb` |
| Auth | ASP.NET Core Identity API endpoints (`MapIdentityApi`), cookie `bt_session` (HttpOnly, SameSite=Strict, Secure outside development, 8 h sliding). Server-side ticket store in `user_sessions`. Password at least 10 characters, unique email |
| API contract | OpenAPI document written at build time to `api/openapi/openapi.json`. TypeScript types are generated with `openapi-typescript` into `web/src/api/schema.d.ts`. Calls go through `openapi-fetch` |
| Dev environment | `docker-compose.yml` runs the API and PostgreSQL. The web app runs separately with `npm run dev`, and Vite proxies `/api` |
| CI | GitHub Actions (`.github/workflows/ci.yml`): build the API, run tests, check the OpenAPI document is current, check the generated TS types are current, lint and build the web app |
| Hosting / deployment | **Prepared, not yet deployed** (30 Nov 2026): web app on Vercel (`web/vercel.json`, proxies `/api`), API on Render free plan in Frankfurt (`render.yaml`, `api/Dockerfile`), PostgreSQL on Neon in Frankfurt. Guide in `docs/deployment.md` |

### Key libraries and versions

**Web (`web/package.json`, semver ranges as declared)**

| Package | Version | Use |
|---|---|---|
| react / react-dom | ^19.2.8 | UI |
| react-router-dom | ^7.18.4 | Routing |
| @tanstack/react-query | ^5.104.3 | Server state, caching, refetch on focus |
| react-hook-form | ^7.90.0 | Forms |
| @hookform/resolvers | ^5.9.2 | Zod integration |
| zod | ^4.6.7 | Form validation |
| recharts | ^3.10.1 | Result charts |
| d3-scale / d3-shape | ^4.0.3 / ^3.2.1 | Custom plume chart |
| openapi-fetch | ^0.17.0 | Typed API client |
| @base-ui/react | ^1.9.0 | Dialog, popover and other primitives |
| motion | ^14.14.0 | Animation |
| lucide-react | ^1.59.0 | Icons |
| @fontsource-variable/archivo | ^5.3.0 | Self-hosted font |
| *dev:* vite ^8.3.0, typescript ~6.0.2, tailwindcss / @tailwindcss/vite ^4.3.3, oxlint ^1.81.0, openapi-typescript ^7.13.0, @vitejs/plugin-react ^6.1.1 | | Build, lint, types |

**API (`*.csproj`)**

| Package | Version |
|---|---|
| Microsoft.AspNetCore.Identity.EntityFrameworkCore | 10.0.13 |
| Microsoft.AspNetCore.OpenApi | 10.0.13 |
| Microsoft.Extensions.ApiDescription.Server | 10.0.13 (writes OpenAPI at build) |
| Microsoft.EntityFrameworkCore.Design | 10.0.13 |
| Npgsql.EntityFrameworkCore.PostgreSQL | 10.0.3 |
| EFCore.NamingConventions | 10.0.1 |
| dotnet-ef (local tool) | 10.0.13 |
| *tests:* xunit 2.9.3, xunit.runner.visualstudio 3.1.4, Microsoft.NET.Test.Sdk 17.14.1, coverlet.collector 6.0.4, Microsoft.AspNetCore.Mvc.Testing 10.0.13, Microsoft.EntityFrameworkCore.Sqlite 10.0.13 | |

---

## 3. Architecture

Three backend projects and one SPA:

| Module | Responsibility | Talks to |
|---|---|---|
| `web/` (React SPA) | Screens, forms and charts. It does **no money arithmetic**: decimals arrive as strings, are formatted with `Intl`, and are compared as text (`compareDecimal`, `isPositive`). They become numbers only for chart geometry (`toPlot`) | API over REST/JSON, same origin via the Vite proxy in development |
| `BusinessTwin.Api` | Auth, validation, ownership guard (`OwnerScope`), optimistic concurrency (`EditConflict`), session store, mapping between DTOs, entities and engine types, problem-details errors | Engine (in-process call), PostgreSQL (EF Core) |
| `BusinessTwin.Engine` | All calculations: `CaseBuilder` → `DemandModel` / `CapacityModel` / `MoneyModel` → `CashFlowSimulator` → `DriverExplainer`. Pure and deterministic, with no I/O | Nothing |
| PostgreSQL | Stores inputs only. Results are recalculated on every request | — |

```mermaid
flowchart LR
    subgraph Browser
        SPA["React SPA (web/)<br/>TanStack Query · openapi-fetch<br/>types from openapi.json"]
    end

    subgraph API["BusinessTwin.Api (ASP.NET Core, .NET 10)"]
        AUTH["Identity endpoints<br/>/api/auth/*<br/>+ SessionStore (ITicketStore)<br/>+ AppUserManager"]
        CTRL["Controllers<br/>Business · Baseline · Scenarios<br/>Sessions · Password"]
        GUARD["OwnerScope<br/>(owner-filtered queries)"]
        CONC["EditConflict<br/>(version check → 409)"]
        MAP["Contracts<br/>EngineMapping · ResultMapping<br/>DecimalStringConverter"]
    end

    subgraph ENG["BusinessTwin.Engine (pure C#)"]
        SE["ScenarioEngine.Simulate /<br/>SummariseBaseline"]
        CB["CaseBuilder"] --> DM["DemandModel"] & CM["CapacityModel"] & MM["MoneyModel"]
        CF["CashFlowSimulator"]
        DE["DriverExplainer"]
        SE --> CB & CF & DE
    end

    DB[("PostgreSQL<br/>inputs only")]

    SPA -- "REST/JSON, cookie bt_session<br/>money as decimal strings" --> AUTH & CTRL
    CTRL --> GUARD --> DB
    CTRL --> CONC
    CTRL --> MAP --> SE
    AUTH --> DB
```

**Request flow for results:** `GET /api/scenarios/{id}/results` → `OwnerScope.Scenarios` loads the scenario with its baseline, changes and estimates → `EngineMapping.ToEngine` → `ScenarioEngine.Simulate` (baseline run plus three case runs) → `ResultMapping.ToDto`. That DTO carries every derived figure (differences, waterfall steps, summaries), so the browser never adds or subtracts money.

---

## 4. Data model

Tables come from `api/BusinessTwin.Api/Data/Entities.cs` and `AppDbContext.cs`, with three migrations: `InitialSchema`, `EditVersions` and `UserSessions`.

| Table | Main fields | Notes |
|---|---|---|
| `users` (Identity `AppUser`) | id, email, password_hash, security_stamp, lockout fields… | Standard Identity columns. Also `roles`, `role_claims`, `user_claims`, `user_logins`, `user_roles`, `user_tokens` (unused by app code) |
| `user_sessions` | id (Guid v7, public), key (secret, unique, max 64), user_id → users, device (e.g. "Chrome on Windows", max 60), ticket (bytes), created_at, last_seen_at, expires_at | Cascade-deleted with the user. Only a coarse device label is kept, with no IP address |
| `businesses` | id, owner_id → users (**unique**), name (100), business_type (default `"salon"`), staff_count, created_at, version | One per owner. Cascade-deleted with the user |
| `baselines` | id, business_id → businesses (**unique**), visits_per_month, average_price, cost_per_service, staff_hours_per_month, service_time_hours, wages_per_month, other_fixed_costs_per_month, cash_on_hand, input_sources (jsonb: field → entered/estimated/sample), updated_at, version | One per business |
| `scenarios` | id, baseline_id → baselines, name (100), horizon_months (default 12, engine max 36), status (`Draft`/`Saved`, text), created_at, version | "Plans" in the UI |
| `changes` | id, scenario_id → scenarios, type (`Hire`/`Price`/`Marketing`, text), start_month, parameters (jsonb: certain values such as hours, cost, new price, rampUpMonths) | Replaced as a whole on every plan save |
| `estimates` | id, change_id → changes, field (50), pessimistic, expected, optimistic | Unique on (change_id, field). Fields: `customersPerMonth`, `newCustomerSharePercent`, `demandChangePercent`, `newCustomersPerMonth` |

Every foreign key cascades on delete, so deleting a user removes everything they own. `businesses`, `baselines` and `scenarios` carry an integer `version` concurrency token.

```mermaid
erDiagram
    users ||--o{ user_sessions : "signed in on"
    users ||--o| businesses : "owns (1 per owner)"
    businesses ||--o| baselines : "has (1)"
    baselines ||--o{ scenarios : "plans built on"
    scenarios ||--o{ changes : "contains"
    changes ||--o{ estimates : "uncertain values"

    users {
        string id PK
        string email
        string password_hash
        string security_stamp
    }
    user_sessions {
        guid id PK
        string key UK
        string user_id FK
        string device
        bytes ticket
        timestamptz last_seen_at
        timestamptz expires_at
    }
    businesses {
        guid id PK
        string owner_id FK,UK
        string name
        string business_type
        int staff_count
        int version
    }
    baselines {
        guid id PK
        guid business_id FK,UK
        numeric visits_per_month
        numeric average_price
        numeric cost_per_service
        numeric staff_hours_per_month
        numeric service_time_hours
        numeric wages_per_month
        numeric other_fixed_costs_per_month
        numeric cash_on_hand
        jsonb input_sources
        int version
    }
    scenarios {
        guid id PK
        guid baseline_id FK
        string name
        int horizon_months
        string status
        int version
    }
    changes {
        guid id PK
        guid scenario_id FK
        string type
        int start_month
        jsonb parameters
    }
    estimates {
        guid id PK
        guid change_id FK
        string field
        numeric pessimistic
        numeric expected
        numeric optimistic
    }
```

---

## 5. API

Source: the controllers in `api/BusinessTwin.Api/Controllers/`, the minimal APIs in `Program.cs`, and `api/openapi/openapi.json`.

### App endpoints

| Method | Path | Purpose | Auth |
|---|---|---|---|
| GET | `/api/health` | Health check, including whether the database is reachable (503 if not) | No |
| GET | `/api/health/live` | Liveness only, no database query (for host health checks and uptime pings) | No |
| GET | `/api/business` | Get the owner's business (404 if none) | Yes |
| PUT | `/api/business` | Create or update name and staff count (version-checked) | Yes |
| DELETE | `/api/business` | Delete the business with its baseline and all plans, keeping the account | Yes |
| GET | `/api/baseline` | Get the baseline values and source labels | Yes |
| PUT | `/api/baseline` | Create or update the baseline (version-checked; 409 if no business yet) | Yes |
| GET | `/api/baseline/summary` | One-month engine run for the dashboard (capacity, served, unserved, utilisation, revenue, contribution, result, cash) | Yes |
| GET | `/api/scenarios` | List plans, newest first, with changes and estimates | Yes |
| POST | `/api/scenarios` | Create a plan (409 if no baseline) | Yes |
| GET | `/api/scenarios/{id}` | Get one plan | Yes |
| PUT | `/api/scenarios/{id}` | Update a plan, replacing its changes (version-checked) | Yes |
| DELETE | `/api/scenarios/{id}` | Delete a plan | Yes |
| GET | `/api/scenarios/{id}/results?months=N` | Three-case month-by-month results, optionally over the first N months (for comparing plans of different lengths) | Yes |
| POST | `/api/scenarios/simulate` | Run unsaved changes (live preview); nothing is stored | Yes |
| POST | `/api/auth/password` | Change password. Keeps this device signed in and signs out the others. Wrong current password counts toward lockout; 429 while locked | Yes |
| GET | `/api/auth/sessions` | List the owner's signed-in devices, current one first | Yes |
| DELETE | `/api/auth/sessions/{id}` | Sign out another device (400 for the current one) | Yes |
| POST | `/api/auth/sessions/sign-out-others` | Sign out every device except this one | Yes |
| POST | `/api/auth/logout` | Sign out this device | Yes |
| DELETE | `/api/auth/account` | Delete the account and all data (cascade) | Yes |

### Identity endpoints (from `MapIdentityApi`, under `/api/auth`)

| Method | Path | Purpose | Auth | Used by web app |
|---|---|---|---|---|
| POST | `/register` | Create account | No | Yes |
| POST | `/login` | Sign in (web app uses `?useCookies=true`) | No | Yes |
| GET | `/manage/info` | Current user (email) | Yes | Yes (`useCurrentUser`) |
| POST | `/manage/info` | Change email or password (built-in) | Yes | No |
| POST | `/refresh` | Refresh a bearer token | No (token) | No |
| GET | `/confirmEmail` | Confirm email link | No | No |
| POST | `/resendConfirmationEmail` | Resend confirmation | No | No |
| POST | `/forgotPassword` | Request reset code | No | No |
| POST | `/resetPassword` | Reset with code | No | No |
| POST | `/manage/2fa` | Two-factor settings | Yes | No |

Errors are RFC problem details. An edit conflict returns 409 with `code: "edit-conflict"`. Engine rule violations become 400 through `InvalidScenarioHandler`. A record belonging to another owner returns 404.

---

## 6. Features

| # | Feature | Where it lives | Status |
|---|---|---|---|
| F1 | **Scenario engine**: baseline run plus three case runs, demand vs capacity (served = min), price change as % demand change, marketing (cost + new customers), hire with hours, cost, customers, new-customer share and ramp-up; stacked price changes (latest replaces earlier) | `api/BusinessTwin.Engine/**` | Complete |
| F2 | **Cash simulation and shortfall flag**: cash carried month to month, every month below zero flagged, lowest cash | `Components/CashFlowSimulator.cs`, `Results.cs`, `ResultParts.tsx`, `ResultCharts.tsx` | Complete |
| F3 | **Driver explanation**: extra-visits contribution, price effect, added wages, marketing costs (adding up to the total difference), revenue lost to unserved demand, break-even visits per month, break-even month, cumulative gap; waterfall | `Components/DriverExplainer.cs`, `Contracts/ResultMapping.cs`, `OutcomePage.tsx`, `ResultCharts.tsx` | Complete |
| F4 | **Registration and sign-in** (cookie auth) | `Program.cs`, `pages/AuthPage.tsx`, `features/auth/auth.ts` | Complete |
| F5 | **Signed-in devices**: list devices, sign out one or all others | `Infrastructure/SessionStore.cs`, `SessionsController.cs`, `components/DevicesMenu.tsx` | Complete |
| F6 | **Change password** with live rule checklist and a warning about which devices will be signed out | `PasswordController.cs`, `Infrastructure/AppUserManager.cs`, `components/ChangePasswordDialog.tsx`, `lib/passwordRules.ts` | Complete |
| F7 | **Forgot or reset password** | Identity endpoints only. `AppUserManager` ends all sessions on reset | Partial: API exists, no UI, and no email sender is configured, so reset codes are never delivered **(assumed: Identity's default no-op email sender)** |
| F8 | **Email confirmation and two-factor** | Identity endpoints only | Not started (no UI, not required at sign-in) |
| F9 | **Account deletion** (cascades to all data) | `Program.cs` (`DELETE /api/auth/account`), `AppShell.tsx` | Complete |
| F10 | **Business deletion** (keep account) | `BusinessController.Delete` | Partial: API only, no UI action found |
| F11 | **Setup wizard**: 5 steps (salon, customers and prices, team time, costs and cash, review) with sample values and a "how sure are you" source label per field | `features/baseline/SetupWizard.tsx`, `fields.ts`, `components/ui/SourcePicker.tsx` | Complete |
| F12 | **Source labels** (entered / estimated / sample) on baseline values | `Baseline.InputSources`, `SourceBadge.tsx`, `SourcePicker.tsx` | Complete for the baseline. Change estimates have no per-value source label **(assumed from the entity shape)** |
| F13 | **Baseline dashboard and business map**: figures entered, customers served, sales, contribution, monthly result, cash after one month, demand vs capacity | `features/baseline/BaselinePage.tsx`, `components/BusinessMap.tsx`, `GET /api/baseline/summary` | Complete |
| F14 | **Decision builder** with live three-case preview (debounced `simulate`), plan name, horizon, add or remove hire/price/marketing changes, P/E/O estimates | `features/scenarios/ScenarioBuilder.tsx`, `ChangeEditor.tsx`, `EstimateRow.tsx`, `changeForm.ts`, `lib/useDebounced.ts` | Complete |
| F15 | **Saved plans** (CRUD) | `ScenariosController.cs`, `features/scenarios/scenarios.ts` | Complete. `Draft` status exists in the schema, but the builder always saves `saved`, so drafts are unused |
| F16 | **Outcome page**: case switch, three-case chart, cash chart, "what changes and why" waterfall, customers and staff time chart, month-by-month table, assumptions, delete plan | `features/scenarios/OutcomePage.tsx`, `ResultParts.tsx`, `components/charts/*` | Complete |
| F17 | **Plans comparison**: pick plans (newest 4 by default), case switch, common comparison period (`?months=`), sort (newest / best result / safest cash / name), highlight conditions (better than no change, cash stays above zero, catches up, serves more customers), sideways scroll | `features/scenarios/PlansPage.tsx`, `PlanPicker.tsx` | Complete |
| F18 | **Assumptions page**: what you entered, how the numbers are worked out, the guesses in your plans, what no one can know for sure | `features/assumptions/AssumptionsPage.tsx` | Complete |
| F19 | **Edit conflicts between devices**: version on business, baseline and plan; 409; "Load the latest / Keep my version" | `Infrastructure/EditConflict.cs`, `Data/IVersioned.cs`, `components/ui/ConflictNote.tsx`, `main.tsx` (refetch on focus) | Complete |
| F20 | **Public landing page** with story bands, FAQ and a "try it" demo using sliders over pre-computed engine runs | `pages/LandingPage.tsx`, `pages/landing/story.ts`, `pages/landing/demoGrid.ts` | Complete |
| F21 | **Exact money end to end** (decimal strings in JSON, OpenAPI `format: decimal`) | `Infrastructure/DecimalJson.cs`, `web/src/lib/format.ts` | Complete |
| F22 | **Contract-first types** with a CI drift check | `api/openapi/openapi.json`, `web/src/api/schema.d.ts`, `ci.yml` | Complete |
| F23 | **Adviser read-only sharing** | — | Not started |
| F24 | **Deployment to EU hosting** | `render.yaml`, `web/vercel.json`, `api/Dockerfile`, `docs/deployment.md` | Partial: config ready, not deployed yet |
| F25 | **Other business types and data import** | `business_type` column defaults to `"salon"`, no UI to change it | Not started |

---

## 7. Screens

Routes are defined in `web/src/App.tsx`. The owner area under `/app` is lazy-loaded.

| Route | Screen | What the user can do |
|---|---|---|
| `/` | Landing page | Read the product story (colour-band sections, FAQ), try the hire demo with sliders (new-customer share 30–90 %, monthly cost €2,000–3,200) and see three cases and lowest cash, then go to sign-up or sign-in |
| `/login` | Sign in | Sign in with email and password (redirects to `/app` if already signed in) |
| `/register` | Create account | Register with email and password (show/hide password, password rules) |
| `/app/setup` | Setup wizard | Enter salon name and staff count, then customers and prices, team time, costs and cash. Label how sure they are about each value, review and save. Also reachable later from the sidebar to edit the baseline |
| `/app` | My salon (baseline dashboard) | See entered figures with source badges, customers served, sales, contribution, monthly result, cash after one month, and a business map of demand vs capacity |
| `/app/decide` | Test a decision | Name a plan, choose a horizon, add hire, price or marketing changes with pessimistic/expected/optimistic estimates, watch the live preview, save |
| `/app/decide/:id` | Edit a plan | Same as above for a saved plan (version-checked save) |
| `/app/plans` | Plans & compare | Choose which plans to compare, switch case, set a common period, sort, highlight plans that meet conditions, scroll sideways, remove a plan from the comparison |
| `/app/plans/:id` | Plan outcome | Switch case; see summary tiles (catches-up month, lowest cash, new visits needed, cash at end), three-case chart, cash chart, waterfall, customers and staff time, month table, assumptions; delete the plan |
| `/app/assumptions` | Assumptions | Read what was entered, how the numbers are calculated, which guesses each plan uses, and the model's limits |
| Sidebar (all `/app` pages) | App shell | Navigate; edit baseline (to setup); open signed-in devices; change password; sign out; delete account (browser confirm) |
| `*` | — | Redirects to `/` |

Guards: `RequireAuth` sends signed-out users to `/login`. `RequireBaseline` sends owners without a business or baseline to `/app/setup`. `GuestOnly` sends signed-in users from `/login` and `/register` to `/app`.

---

## 8. Tests

| Project | Type | Count | Covers |
|---|---|---|---|
| `api/BusinessTwin.Engine.Tests` (`ReferenceCaseTests.cs`) | Unit tests against hand-worked reference cases | 14 `[Fact]`/`[Theory]` attributes | Baseline summary, cash accumulation, hire adding only new customers to demand, hire drivers and break-even, per-case estimates, cash shortfall flags, marketing demand beyond capacity being unserved, price change start month, stacked price changes, drivers adding up to the total in every case, ramp-up, `FirstMonths` equalling the opening months of the full run |
| `api/BusinessTwin.Api.Tests` | HTTP integration tests (`WebApplicationFactory`, in-memory SQLite) | 23 (7 edit conflict, 8 password, 8 session) | Version conflicts on business, baseline and plan; replacing a plan's changes; "keep my version"; double create; simultaneous saves; password change, reset and built-in change ending sessions; wrong or weak or same password; sessions listed per owner, cross-owner sign-out blocked, account deletion ending sessions |
| `web/` | — | 0 | **No frontend tests** (no test runner in `package.json`) |

**Run:** `cd api && dotnet test` (no database server needed). CI runs the same on every push and pull request, plus web lint and build.

**Not covered:** PostgreSQL-specific behaviour (`numeric`, `jsonb`) is not tested, as `ApiFactory.cs` notes. No API tests target the business, baseline or scenario CRUD paths or `/results` and `/simulate` directly, beyond what the conflict tests exercise. The ownership guard is tested only for sessions, not for plans or baselines **(assumed from the test names)**. There are no UI or end-to-end tests.

---

## 9. Setup

**Requirements:** .NET 10 SDK, Node 24, and Docker (or your own PostgreSQL 16+).

```bash
# Database + API (migrations run on start in Development)
cp .env.example .env              # set POSTGRES_PASSWORD
docker compose up --build         # API on http://localhost:5175

# Web app
cd web && npm install && npm run dev   # http://localhost:5173, proxies /api to the API
```

API without Docker:

```bash
cd api
dotnet user-secrets --project BusinessTwin.Api set ConnectionStrings:Default "Host=localhost;Port=5432;Database=businesstwin;Username=businesstwin;Password=<password>"
dotnet run --project BusinessTwin.Api      # OpenAPI at /openapi/v1.json in Development
```

Other commands: `npm run gen:api` (regenerate TS types after an API build), `npm run lint`, `npm run build`, and `dotnet ef migrations add <Name> -p BusinessTwin.Api -o Data/Migrations` (after `dotnet tool restore`).

**Environment variables and configuration keys (names only)**

| Name | Where | Purpose |
|---|---|---|
| `POSTGRES_PASSWORD` | `.env` (Compose) | Database password for the `db` service and the API connection string |
| `ConnectionStrings__Default` | API env / user-secrets `ConnectionStrings:Default` | PostgreSQL connection string |
| `ASPNETCORE_ENVIRONMENT` | API | `Development` enables OpenAPI and non-Secure cookies over HTTP |
| `Database__MigrateOnStartup` | API config (`true` in `appsettings.Development.json`) | Apply EF migrations on start |
| `Cors__AllowedOrigins__0…` | API config `Cors:AllowedOrigins` | Only needed when the SPA is served from another origin |
| `API_URL` | Vite dev server (optional) | Point the `/api` proxy at another API instance |

---

## 10. Known issues, TODOs and unfinished parts

There are no `TODO`, `FIXME` or `HACK` comments in the source. The items below come from reading the code and `docs/architecture.md` ("Open design questions").

1. **Not deployed yet.** Hosting config is ready (Vercel + Render + Neon, see `docs/deployment.md`) but the services have not been created. Free-tier limits apply: Render cold starts after about 15 minutes idle, no backups.
2. **Password reset flow is incomplete.** `/forgotPassword` and `/resetPassword` are exposed, but there is no UI and no `IEmailSender`, so codes are not sent **(assumed: the default no-op sender)**. The same applies to email confirmation.
3. **Unused Identity endpoints are public.** Bearer-token login and `/refresh`, `/manage/2fa` and `/confirmEmail` are mapped by `MapIdentityApi` but the app does not use them. This is extra attack surface to review or remove.
4. **Draft plans are unused.** `ScenarioStatus.Draft` exists and the API accepts it, but the UI always saves `saved`.
5. **Business deletion has no UI.** `DELETE /api/business` exists but only account deletion appears in the sidebar.
6. **Account deletion uses `window.confirm`.** The rest of the app uses Base UI dialogs.
7. **`business_type` is fixed to `"salon"`**, with no API field or UI to set it.
8. **Adviser role is not built**: no sharing table and no role checks.
9. **Test gaps**: no frontend tests, no PostgreSQL integration tests, no API tests for ownership isolation on plans and baselines or for the results/simulate endpoints.
10. **Landing demo data is hard-coded** (`demoGrid.ts`, pasted engine output). It drifts silently if the engine or the story salon changes, and nothing regenerates or checks it **(assumed: no script found)**.
11. **Model limits** (from docs): payment timing, holiday allowance and one-off recruitment costs are not modelled. How to combine the three cases is open, since all-pessimistic may exaggerate the downside. Sensitivity charts are "later".
12. **Stray root `package-lock.json`** with no `package.json` at the repo root (empty lockfile).
13. **Dockerfile copies `BusinessTwin.Engine.Tests.csproj`** but not `BusinessTwin.Api.Tests.csproj`. This is harmless, because only the API project is restored, but the two are inconsistent.
14. **Session cleanup** happens inside `SessionStore` when sessions are touched. There is no background job, so expired rows of inactive users can linger until the next store call **(assumed from `SessionStore.cs` lines ~40–45)**.
15. **Hire-first question is still open**: the docs leave it to usability testing whether to narrow scope to hiring first.

---

## 11. Business impact

What each feature removes for a salon owner, compared with deciding on gut feeling or a home-made spreadsheet.

| Feature | Manual task or problem it removes |
|---|---|
| F1 Scenario engine | Building and maintaining a spreadsheet model of demand, capacity, costs and cash, and getting the formulas right |
| F1 New vs moved customers on a hire | The common mistake of counting all of a new worker's customers as extra sales, when some just move from colleagues |
| F1 Demand vs capacity | Assuming more customers always means more sales. It shows when staff time caps what can be served (unserved demand) or sits idle |
| F1 Ramp-up | Assuming a new worker is fully booked from day one |
| F2 Cash simulation and shortfall flag | Checking by hand, month by month, whether wages paid before revenue arrives will empty the bank account. It removes the surprise of a profitable plan that runs out of cash first |
| F3 Drivers, break-even month, break-even visits | Working out why a plan helps or hurts, when it pays off, and how many extra visits are needed to cover the new cost |
| Three cases (F1, F14, F16) | Relying on one optimistic guess. The owner sees bad, normal and good outcomes without building three spreadsheets |
| F4–F6, F9 Auth, devices, password, account deletion | Worry about who can see the business figures. The owner can end a lost phone's session and remove all their data themselves |
| F11 Setup wizard with sample values | Not knowing which figures to collect. It guides the owner step by step and lets them start from a sample salon |
| F12 Source labels | Forgetting which numbers were real and which were guesses or sample values |
| F13 Baseline dashboard and business map | Calculating today's monthly result, contribution and staff utilisation by hand |
| F14 Live preview | Re-running a model after every tweak. Results update while the owner types |
| F15 Saved plans | Keeping copies of spreadsheet versions for each idea |
| F16 Outcome page | Turning numbers into charts and a month table to understand or explain a decision (for example to a partner, bank or accountant in the owner's session) |
| F17 Plans comparison | Lining up alternatives by hand and making sure they are compared over the same period and on the same measures |
| F18 Assumptions page | Not knowing what the model assumes or ignores. It makes the limits visible, so results are not taken as a prediction |
| F19 Edit conflicts | Silently losing changes made on a phone when the laptop saves an older version |
| F20 Landing demo | Having to sign up before seeing whether the tool is useful |
| F21 Exact money | Rounding drift and browser-vs-server disagreements in euro figures |
| F22 Contract-first types | (Developer-facing) Frontend and API drifting apart unnoticed |
