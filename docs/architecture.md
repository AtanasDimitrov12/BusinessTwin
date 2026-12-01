# Architecture

Condensed from the Business Twin Design Document (17 Oct 2026). It describes the **planned** design of the proof of concept; keep it in step with the code as it is built and record new decisions with their reason.

## Overview

One repository, two separated applications:

- `web/` – React + TypeScript SPA (Vite). Forms, business map, scenario builder, comparison charts. **Never calculates money.**
- `api/` – ASP.NET Core solution in C# with three projects: the API, the **scenario engine** class library, and the engine test project.
- PostgreSQL stores inputs only. Docker Compose runs the API and a local database for development.

The most important split is not frontend/backend but **scenario engine vs everything else**. The engine has no web or database code, so it can be tested on its own against reference cases and reused later.

## Key architectural decisions

| Decision | Why |
|---|---|
| One business type first: small service businesses (salon/barbershop) | A generic model would be too complex or too vague; other types later via templates, not architecture changes |
| All calculations in a separate C# scenario engine, called only by the API | One place for formulas, so numbers can't drift between browser and server; reference cases become unit tests |
| Exact money: C# `decimal`, PostgreSQL `numeric` | Binary floating point (JS default) can't represent many decimal amounts; cents drift over months × 3 cases undermines trust |
| Demand and capacity modelled separately; served = min | Salons are limited by staff time; a hire adds slots not customers, marketing adds customers not slots |
| New vs moved customers explicit on a hire | Treating all of a new stylist's customers as new overstates the benefit; no reviewed tool asks this |
| Month-by-month profit **and** cash, shortfall flag | Wages start on day one, customers arrive gradually; a one-month view hides early cash problems |
| Three cases instead of one forecast | Owner estimates are uncertain; three cases are understandable without probability |
| Every value labelled entered / estimated / calculated; Driver Explainer | Turns the model from a black box into something the owner can follow and question |
| Results recalculated, not stored | Saved plans always match their assumptions; formula fixes apply to all plans; fast enough at PoC size |
| One owner-focused web app (SPA behind login) | Adviser views plans with the owner; SSR/SEO add nothing behind a login |
| React, ASP.NET Core, PostgreSQL, REST + JSON, OpenAPI → generated TS types | Ecosystem for forms/charts; built-in decimal, strong typing, OpenAPI support; relational model + exact numeric |
| EU hosting, CI as part of the design | Business and personal data of EU users; CI builds both apps and runs engine tests on every push |

## C4 Level 1 – Context

- **Salon owner** (primary): gathers current figures, enters the baseline, adds changes, compares scenarios, saves plans.
- **Adviser** (optional): accountant or coach who looks at a saved plan with the owner (owner's session now; read-only view later).
- Business Twin complements booking, sales and bookkeeping tools. The owner reads past figures there and enters them manually; automatic import is a future dependency.

## C4 Level 2 – Containers

| Container | Tech | Responsibility |
|---|---|---|
| Web application | React + TS, Vite SPA | Baseline form, business map, scenario builder, comparison dashboard, charts; every number labelled |
| API application | ASP.NET Core Web API (C#) | Sign-in, validation, ownership checks, REST endpoints; hosts the scenario engine |
| Database | PostgreSQL | Users, businesses, baselines, scenarios, changes, estimates (inputs only) |
| API contract | OpenAPI | TypeScript types generated for the web app |

Web ↔ API: REST over HTTPS, JSON, HTTP-only session cookie. API ↔ DB: EF Core over an encrypted connection. The DB is never reachable from the browser.

## C4 Level 3 – API components

- **Authentication** – sign-up, sign-in, password hashing via ASP.NET Core Identity; HTTP-only session cookie.
- **Business & Baseline endpoints** – save/read the business and the monthly baseline with source labels; return the baseline summary for dashboard and business map.
- **Scenario & Change endpoints** – create scenarios on a baseline; add, adjust, remove hire/price/marketing changes with their three-case estimates.
- **Results endpoint** – load baseline + changes, call the engine, return month-by-month results for three cases, cash shortfall flags and key drivers.
- **Validation & Ownership guard** – check ranges and units before the engine; limit every query to the signed-in owner's business.
- **Scenario engine** (class library) – Demand Model, Capacity Model, Money Model, Cash-flow Simulator, Case Builder, Driver Explainer. See `calculation-model.md`.
- **Data access** – EF Core context with migrations.

## Data model (first version)

| Table | Contents |
|---|---|
| `users` | Account identity and password hash (ASP.NET Core Identity) |
| `businesses` | The owner's salon, business type, staff count. One business per owner in the PoC |
| `baselines` | Customers/month, average price, cost per service, staff hours, service time, wages, other fixed costs, cash on hand (money as `numeric`), plus `input_sources` recording entered/estimated per field |
| `scenarios` | Named what-if on a baseline, horizon in months, status draft or saved |

`businesses`, `baselines` and `scenarios` also carry a `version` (optimistic concurrency, see Implementation decisions).

| `changes` | One change in a scenario: type (hire, price, marketing), start month, type-specific parameters as `jsonb` (new change types need no new table) |
| `estimates` | Pessimistic, expected and optimistic value of each uncertain field of a change |
| `user_sessions` | One signed-in browser: secret lookup key, user, coarse device label, serialised sign-in ticket, signed in / last seen / expires. Deleted with the user |

Each table matches a step in the BPMN process. No results table: results are always recalculated.

## Security and privacy

Roles: `owner` (PoC); `adviser` planned, read-only on plans an owner explicitly shares.

Mapped to OWASP Top 10:2025:

- Broken access control – every query filtered by the signed-in owner's business.
- Authentication failures – ASP.NET Core Identity, no custom password code; HTTP-only cookie. Sessions are kept server-side, so the owner sees every signed-in device and can sign one out, and deleting the account ends every session at once.
- Injection – EF Core parameterised queries; every request validated before the engine.
- Security misconfiguration – HTTPS only, CORS limited to the app's own domain, secrets in environment variables.

Privacy: collect only the figures the model needs (sessions keep a coarse device label such as "Safari on iPhone", no IP address or full user agent; expired sessions are deleted), fictional/anonymised data in tests, owner can delete their business with all scenarios, or their whole account, and the UI states that results are estimates, not financial advice.

## Implementation decisions (PoC build, 17 Oct 2026)

Decisions made while setting up the code, with their reason.

| Decision | Why |
|---|---|
| .NET 10 (LTS), solution file `BusinessTwin.slnx` | Current LTS release; `.slnx` is the SDK's default solution format |
| Decimals travel as JSON **strings** (`"1234.50"`), via `DecimalStringConverter`; OpenAPI describes them as `string`, format `decimal` | JSON numbers become binary floats in JavaScript. Strings keep money exact, and the generated TS type (`string`) stops accidental arithmetic. The web app formats them with `Intl.NumberFormat`, which formats numeric strings exactly |
| Engine values are exact, with no rounding inside the engine | Rounding is a display concern; rounding in between would let cents drift over months × cases |
| OpenAPI document written to `api/openapi/openapi.json` on every build; web types generated with `openapi-typescript`, calls via `openapi-fetch` | Contract-first without running the API; CI fails when either file is stale |
| Auth: ASP.NET Core Identity API endpoints under `/api/auth`, cookie mode (`login?useCookies=true`), cookie `bt_session` HttpOnly, SameSite=Strict, Secure outside development | No custom password code; SameSite=Strict plus JSON-only endpoints covers CSRF for a same-origin SPA |
| In development Vite proxies `/api` to the API | Same origin, so the cookie stays first-party and CORS is not needed. CORS is only enabled when `Cors:AllowedOrigins` is set |
| Ownership guard = `OwnerScope` service; controllers read owner data only through its pre-filtered queries | One place enforces the ownership rule; another owner's data returns 404 |
| Snake_case tables and columns (`EFCore.NamingConventions`), Identity tables renamed (`users`, `roles`, `user_claims` …) | Matches the data model names and PostgreSQL conventions |
| Change parameters (`changes.parameters`) and baseline source labels (`baselines.input_sources`) stored as `jsonb` | As designed: new change types need no new table |
| Money columns `numeric(14,2)`; quantities, service time and estimates `numeric(12,4)` | Exact storage; estimates include shares such as 0.35 |
| Migrations run on start-up only when `Database:MigrateOnStartup` is true (development) | Convenient locally; production applies migrations deliberately |
| Connection string only from configuration (env var `ConnectionStrings__Default`, user-secrets locally, `.env` for Compose) | No secrets in the repo. Production connection strings must use `SSL Mode=Require` (encrypted API ↔ DB link) |
| `react-router-dom` added for routing in the SPA | Not in the original stack list; it is the conventional choice and the app has several screens |
| Scenario endpoints: CRUD on `/api/scenarios`, `GET /api/scenarios/{id}/results`, and `POST /api/scenarios/simulate` (runs unsaved changes, nothing stored) | The builder shows a live preview while the owner types, without saving drafts and without calculating in the browser (debounced, ~450 ms) |
| `GET /api/scenarios/{id}/results?months=N` runs a plan over its first N months only (engine: `ScenarioInput.FirstMonths`) | Plans & compare puts plans of different lengths side by side. A 24-month total next to a 12-month total is not a fair comparison, and the browser may not cut or re-add money itself, so the engine re-runs each plan over the shortest common period. Each month depends only on earlier months, so this equals the opening months of the full run (covered by an engine test) |
| Results DTO includes every derived figure the screens need: totals, scenario − baseline differences, per-month differences, waterfall bar positions | The browser never subtracts or adds money; it only formats strings and draws |
| Charts: decimal strings are converted to numbers **only for chart geometry** (`toPlot`); tooltips and labels show the API's exact strings | Recharts needs numbers to position bars; the displayed values stay exact |
| Changes stored flat: certain parameters in `changes.parameters` (jsonb), uncertain ones as `estimates` rows (`customersPerMonth`, `newCustomerSharePercent`, `demandChangePercent`, `newCustomersPerMonth`) | As designed; one `ChangeDto` with nullable type-specific fields keeps OpenAPI and TS types simple |
| Frontend styling: Tailwind CSS v4 with design tokens in `web/src/index.css`, palette and type from the Figma Make prototype, navy from the logo; light theme only | Same visual language as the prototype the owner tested; tokens keep colours consistent across UI and charts |
| Fonts self-hosted via `@fontsource`; icons from `lucide-react` | No requests to Google Fonts (GDPR, see `ux-design-research.md`) |
| Public landing page at `/`, sign-in at `/login` and `/register`, owner area under `/app` (lazy-loaded) | Explains the product before sign-up; the landing page does not download the charting library |
| Validation happens twice: the API (DTO attributes, `ChangeDto.Validate`, `HorizonProblem`) and the engine (`ScenarioEngine.Validate`). The engine throws `InvalidScenarioException`, which `InvalidScenarioHandler` turns into a 400 problem response (23 Oct 2026) | The engine stays safe on its own, and an input that slips past the API is the owner's error (400), not a server error (500). A new engine rule must also be added on the API side so the owner gets a field-level message |
| `DELETE /api/auth/account` deletes the Identity user; the business, baseline, scenarios, changes and estimates go with it by database cascade (23 Oct 2026) | Privacy: the owner can remove all their data, including the account itself. Deleting only the business (`DELETE /api/business`) keeps the account |
| `rampUpMonths` is stored in `changes.parameters` (decimal map) and converted back to `int` when read | Keeps one jsonb map per change; the value is always written from an `int`, so the conversion is exact |
| Landing-page example figures are real engine output for a labelled sample salon, pasted in as text | No invented marketing numbers; nothing is calculated in the browser |
| **Edits from two devices: optimistic concurrency** (15 Nov 2026). `businesses`, `baselines` and `scenarios` have an integer `version`, configured as an EF Core concurrency token. DTOs return it; every save sends back the version the client loaded. `EditConflict.Claim` refuses a save whose version is not the stored one (409, problem `code: "edit-conflict"`) and otherwise bumps it, so EF writes the row with `WHERE version = loaded` and a save that races past the check fails too (`DbUpdateConcurrencyException`, turned into the same 409). Saving without a version when the row already exists (set-up finished on another device) is also a conflict. The web app then offers **Load the latest version** or **Keep my version** (`ConflictNote`); queries refetch on window focus | Before this, the last save silently won, and because a plan save replaces all its changes, a change added on one device could vanish. Alternatives rejected: last write wins (silent data loss); pessimistic edit locks (stuck locks when a phone sleeps or a tab closes, heartbeats needed); one session per account (owners use phone and laptop on purpose, and it does not cover two tabs); real-time sync with SignalR or CRDTs (far beyond the PoC budget). Optimistic concurrency fits rare conflicts between one owner's devices and is EF Core's standard approach (Microsoft, n.d.-a); 409 Conflict is the HTTP status for a request that conflicts with the current state of the resource (Fielding et al., 2022). An app-managed integer was chosen over PostgreSQL's `xmin` because it changes on every save even when no column changed, and it behaves the same on SQLite, so the API tests run without a database server |
| **Signed-in devices: server-side sessions** (15 Nov 2026). The Identity cookie gets a `SessionStore` (`Infrastructure/SessionStore.cs`, an `ITicketStore`): the sign-in ticket is stored in `user_sessions` and the cookie only carries a random 256-bit key. `GET /api/auth/sessions` lists the owner's unexpired sessions (this device first, marked `isCurrent` through a `bt:session` claim added when the ticket is read), `DELETE /api/auth/sessions/{id}` signs one other device out, `POST /api/auth/sessions/sign-out-others` signs out all but this one. "Last seen" is written at most once a minute. The sidebar shows "Signed-in devices" with a count and a popover list | With tickets only inside cookies (the default) the server cannot know or end sessions (Microsoft, n.d.-c). Showing devices helps the owner understand edit conflicts ("changed on another device") and spot a session they do not recognise. "Signed in" is exact; "active now" means seen in the last five minutes, since live presence would need heartbeats or SignalR. Data minimisation (GDPR art. 5(1)(c); European Parliament & Council of the European Union, 2016): the device label is derived from the user agent and the user agent itself is not kept. Cost: one indexed lookup per request, negligible at PoC scale. Deleting a row ends that session on its next request; deleting the account cascades to all its sessions, which closes the gap where an old cookie stayed valid until it expired |
| **Change password in the app** (21 Nov 2026): `POST /api/auth/password` with the current and new password. On success this device is signed in again with the new security stamp (`RefreshSignInAsync`). Ending sessions lives in `AppUserManager` (Identity's user manager, overridden): a password **change** deletes every other session of the account, a password **reset** (forgot password, not signed in) deletes all of them. That covers every path that sets a password, including Identity's built-in `/manage/info` and `/resetPassword`. A wrong current password returns a field error and counts towards the sign-in lockout (`AccessFailedAsync`); while locked out the endpoint answers 429. The web app opens it as a modal from the sidebar (Base UI Dialog) with a live checklist of the password rules, and **warns before the change** which other devices will be signed out (named from `GET /api/auth/sessions`; the button reads "Change and sign out others") | Identity's built-in `POST /manage/info` changes the password but does not renew the current sign-in, so Identity's periodic security-stamp check would also sign out the device that made the change. Other devices are always signed out, because the new security stamp would end them within the check interval anyway; doing it at once is clearer and safer after a password change. Counting wrong attempts stops this endpoint from being a way around the sign-in lockout |
| Plan save adds the replacement changes explicitly (`db.Changes.AddRange`) (15 Nov 2026) | Bug found by the new API tests: new change rows already carry a Guid v7 id, so EF Core took them for existing rows and sent `UPDATE`s, and editing a saved plan failed |
| **Free hosting for testing** (30 Nov 2026): web app on Vercel, API on Render (Docker, Frankfurt), PostgreSQL on Neon (Frankfurt); see `docs/deployment.md`. Vercel rewrites `/api/*` to the API, so the browser sees one origin. Data Protection keys are stored in the database (`data_protection_keys`), `X-Forwarded-Proto` is trusted, and `GET /api/health/live` answers without a database query | Same-origin keeps the `SameSite=Strict` session cookie first-party, with no CORS. Render's free PostgreSQL is deleted after 30 days, so the database is on Neon, which does not expire. Free containers restart often, and keys held in memory would sign everyone out on each restart. TLS ends at Render's proxy, so without the forwarded scheme HTTPS redirection would loop. Health checks that queried the database would keep Neon's compute awake and use up its free hours |
| **Quality pass: security, observability, testing** (1 Dec 2026). Rate limits (ASP.NET Core rate limiter: 10/min per client on sign-in, registration, password change and deletion; 300/min per owner on the API), explicit lockout (5 attempts, 15 min), `Sec-Fetch-Site` cross-site guard, security headers on the API and a strict CSP on the web app (`vercel.json`, also served by `vite preview` so tests run under it), `__Host-` session cookie, unused Identity endpoints answer 404, re-entering the password to delete the account, 64 KB request cap, missing JSON fields are errors. EF Core retries transient database errors. Server-Timing, request and slow-SQL logging, optional OTLP export. See `docs/security.md`, `docs/monitoring.md`, `docs/testing.md` | The PoC is now online with real test users, so the OWASP Top 10 risks apply. Each control is the framework's standard mechanism (no custom crypto or auth) and has a test that attacks it. The cross-site guard uses Fetch Metadata because Origin/Host comparison does not work behind the Vercel → Render proxy (the API sees Render's host). Mutation testing was added because a passing suite does not show that the tests catch mistakes; it found an untested capacity formula. Tests on PostgreSQL were added because SQLite cannot sort `DateTimeOffset` or serve concurrent requests, and does not run the real migrations |
| API tests (`BusinessTwin.Api.Tests`): the real app in memory (`WebApplicationFactory`) on in-memory SQLite (15 Nov 2026) | Tests auth, ownership and concurrency through HTTP without Docker or PostgreSQL (Microsoft, n.d.-b). PostgreSQL-specific behaviour (`numeric`, `jsonb`) is not covered by them |

## Maintenance notes

- **New change type**: engine `Inputs.cs` (new record) → `CaseBuilder` / `DemandModel` (and `DriverExplainer` if it has its own driver) → reference tests; then the `ChangeType` enum, `ChangeDto` fields and validation, and both directions of `EngineMapping`. No DB migration is needed: certain parameters go in `changes.parameters` (jsonb), uncertain ones in `estimates`.
- **New engine rule**: add it in `ScenarioEngine.Validate` and on the API side (DTO or controller), see the validation decision above.
- **DB schema change**: edit the entities or `AppDbContext`, then from `api/` run `dotnet ef migrations add <Name> -p BusinessTwin.Api -o Data/Migrations`. In development it is applied on start-up (`Database:MigrateOnStartup`).
- **New editable table**: implement `IVersioned`, mark `Version` with `IsConcurrencyToken()`, return it in the DTO, accept `int? Version` on the save request and call `EditConflict.Claim` before changing the row. Child rows (like a plan's changes) are covered by their parent's version as long as they are only saved through the parent.
- **DTO change**: building the API rewrites `api/openapi/openapi.json`. Run `npm run gen:api` in `web/` afterwards, or the frontend drifts from the API (CI fails on a stale file).

## References

Fielding, R., Nottingham, M., & Reschke, J. (Eds.). (2022). *HTTP semantics* (RFC 9110). RFC Editor. https://www.rfc-editor.org/rfc/rfc9110

Microsoft. (n.d.-a). *Handling concurrency conflicts*. Microsoft Learn. Retrieved November 15, 2026, from https://learn.microsoft.com/en-us/ef/core/saving/concurrency

European Parliament & Council of the European Union. (2016). *Regulation (EU) 2016/679 (General Data Protection Regulation)*. Official Journal of the European Union, L 119. https://eur-lex.europa.eu/eli/reg/2016/679/oj

Microsoft. (n.d.-b). *Integration tests in ASP.NET Core*. Microsoft Learn. Retrieved November 15, 2026, from https://learn.microsoft.com/en-us/aspnet/core/test/integration-tests

Microsoft. (n.d.-c). *Use cookie authentication without ASP.NET Core Identity* (section "ITicketStore" / server-side session store). Microsoft Learn. Retrieved November 15, 2026, from https://learn.microsoft.com/en-us/aspnet/core/security/authentication/cookie

## Open design questions

- Build hire first, then price and marketing? Follow research and usability-test evidence.
- How to combine the three cases (all-pessimistic may exaggerate downside); sensitivity charts later.
- Timing of money: payment timing, annual holiday allowance, one-off recruitment costs.
- Adviser role: a sharing table and a second role check if advisers prove important.
- Data import and other business types stay roadmap items.
