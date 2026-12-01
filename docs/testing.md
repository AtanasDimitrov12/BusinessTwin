# Testing

Every type of test the project has, what it proves, how to run it, and which CI job runs it. The goal is not coverage for its own sake but tests that **fail when something is wrong**. That is checked directly with mutation testing and by deliberately breaking security controls.

## Overview

| Type | Tool | Where | What it proves | CI job |
|---|---|---|---|---|
| Unit: hand-worked reference cases | xUnit | `api/BusinessTwin.Engine.Tests/ReferenceCaseTests.cs`, `EngineRuleTests.cs` | The formulas give the numbers worked out by hand: break-even, ramp-up, capacity at non-hour service times, cash of exactly €0, engine input rules | `api` |
| Property-based | xUnit + seeded random generator | `Engine.Tests/PropertyTests.cs` | 13 rules that must hold for **every** valid input, checked on 2,000 random salons and plans each: served = min(demand, capacity), money adds up, cash carries forward, drivers sum to the total difference, a better guess never gives a worse month, determinism, and more | `api` |
| Mutation | Stryker.NET | `Engine.Tests/stryker-config.json` | That the engine tests notice when the code is wrong: Stryker changes the code in 157 ways (`<` → `<=`, `/` → `*`, removed lines) and checks a test fails. **Score 97.8%** (134 killed, 1 timeout, 3 survivors that cannot change any result). CI fails below 90% | `mutation` |
| Integration: API over HTTP | xUnit + `WebApplicationFactory` | `api/BusinessTwin.Api.Tests` | The real API in memory: auth required everywhere, owner isolation, validation of 30+ broken inputs, edit conflicts, sessions and passwords, security headers, cookie flags, CSRF guard, lockout, rate limits, exact money in JSON, results consistent across endpoints | `api` (SQLite), `api-postgres` |
| Integration: real database | same suite on PostgreSQL 18 | `BT_TEST_POSTGRES` | The same 106 tests on a fresh PostgreSQL database per test class, built by the **real EF Core migrations** (`numeric`, `jsonb`, concurrency tokens, cascades), plus a 100-concurrent-request test SQLite cannot run | `api-postgres` |
| Contract | OpenAPI + `openapi-typescript` | `api/openapi/openapi.json`, `web/src/api/schema.d.ts` | Browser and API agree on every request and response shape; every model change has a migration | `api`, `web` |
| Frontend unit | Vitest + Testing Library | `web/src/**/*.test.ts` | Decimal-string helpers (sign, comparison, formatting, never float arithmetic), the number parser ("9.000" is refused, not read as 9), form ↔ API conversion, retry policy, password rules, debouncing. 101 tests, **99% line coverage** of the logic modules; CI fails below 90% | `web` |
| End-to-end | Playwright | `web/e2e/*.spec.ts` | The real stack in Chromium (PostgreSQL ← API ← built web app with production headers), desktop and phone: the owner journey, auth redirects, wrong and weak passwords, duplicate email, delete account, password change signing out another device, two devices editing the same plan. Every test fails on a JavaScript error or a CSP violation | `e2e` |
| Accessibility | axe-core in Playwright, Lighthouse | `web/e2e/accessibility.spec.ts` | No serious or critical WCAG 2.1 A/AA violations on any page | `e2e`, `performance` |
| Security (DAST, SAST, secrets) | OWASP ZAP baseline, CodeQL, gitleaks | `ci.yml`, `codeql.yml`, `.gitleaks.toml` | Passive scan of the running app (report); static analysis of C# and TypeScript; no secret ever committed | `dast`, `codeql`, `secrets` |
| Performance: budgets | xUnit | `Engine.Tests/PerformanceTests.cs`, `Api.Tests/PerformanceTests.cs` | The largest plan (36 months, 10 changes) runs in < 5 ms median in the engine and answers in < 150 ms p95 through the API; run time grows linearly with the horizon; pages that load on every visit answer in < 100 ms p95 | `api`, `api-postgres` |
| Performance: load | k6 | `perf/load-test.js` | 20 owners using the app at once for a minute on the real stack: < 1% errors, p95 < 400 ms for previews and results, < 250 ms for the dashboard and plan list | `performance` |
| Performance: page speed | Lighthouse CI | `web/lighthouserc.cjs` | Mobile, throttled: performance ≥ 85, accessibility ≥ 95, best practices ≥ 90, SEO ≥ 90; FCP < 2.5 s, LCP < 3.5 s, CLS < 0.1, TBT < 300 ms. Measured 1 Dec 2026: landing page 98 / 100 / 96 / 92, sign-in 99 | `performance` |
| Production monitoring | GitHub Actions schedule | `.github/workflows/monitor.yml` | The live app every hour: up, database reachable, response times, security headers; restarts the API on failure when a Render deploy hook is configured | `monitor` |

## Bugs these tests found while being written (1 Dec 2026)

Each of these would have reached owners:

1. **A missing field was silently saved as 0.** A baseline sent without `wagesPerMonth` was stored as €0 wages. Fixed by making missing JSON constructor parameters an error (`RespectRequiredConstructorParameters`). Found by `ValidationTests`.
2. **"Continue" on the last input step skipped the review.** React reused the same `<button>` for "Continue" and "Save" and turned it into a submit button during the click, so the browser submitted the wizard. Fixed with separate keys. Found by the e2e journey.
3. **Signing in lost the page you came from.** A signed-out owner opening a deep link was always sent to My salon after signing in. Found by `auth.spec.ts`.
4. **Text below WCAG AA contrast.** The "faint" grey (3.3:1), the red result text on peach (4.2:1) and the dimmed landing-story steps were all too low. Darkened to at least 4.5:1. Found by axe.
5. **Sign-in page slow to paint.** It waited for the "already signed in?" check before showing the form (LCP 3.3 s on a throttled phone). Now the form shows straight away (LCP 0.75 s). Found by Lighthouse.
6. **Engine gaps found by mutation testing (85.5% before).** Capacity `hours / service time` could become `hours × service time` unnoticed, because every test salon had one-hour services. Cash of exactly zero, combined break-even costs and the engine's own input checks were not pinned down either. Covered now (97.8%).

Also proven by deliberately breaking the code and running the suite:
- removing `[Authorize]` from the plans controller fails 3 tests;
- removing the owner filter fails 22 tests;
- disabling the cross-site guard fails 2 tests.

## Code coverage

Measured 1 Dec 2026. Migrations and compiler-generated code are left out of the figures.

| Part | Lines | Branches | How |
|---|---|---|---|
| Scenario engine | 99.5% | — | `cd api && ./coverage.sh` (coverlet + ReportGenerator) |
| API | 89.4% | — | same |
| Engine + API together | 90.9% (1,342 of 1,475) | 80.4% (312 of 388) | same; HTML report in `api/coverage-report/index.html` |
| Web logic modules (`lib`, `api/client`, form conversion, result helpers) | 99.3% | 96.4% | `cd web && npm run test:coverage`; HTML in `web/coverage/index.html`; CI fails below 90% lines / 85% branches |

React screens are covered by the end-to-end tests, not by unit-test coverage. Every CI run shows both summaries on the run page and uploads the HTML reports as artifacts (`api-coverage-report`, `web-coverage`).

Where the API is not covered, and why:
- `InvalidScenarioHandler` (9%): only runs if a rule slips past the API's own validation, which the tests show never happens.
- `SlowQueryInterceptor` (0% of the logging branch): only logs SQL slower than 250 ms, which the test database never produces.
- `DecimalAsStringSchemaTransformer` (0%): runs when the OpenAPI document is generated at build time, not in tests. Its output is checked by the CI contract step instead.
- The race branch of `EditConflict` (66%): two saves landing in the same millisecond.
- The OpenTelemetry setup in `Observability`: off unless an export endpoint is configured.

Coverage shows which code ran, not whether a wrong result would be noticed. The mutation score (97.8%) is the stronger measure for the engine.

## Running the tests

```bash
# Engine + API, fast (in-memory SQLite, no server needed)
cd api && dotnet test

# The same API suite on PostgreSQL (throwaway container)
docker run --rm -d --name bt-pg -p 55432:5432 -e POSTGRES_PASSWORD=test postgres:18-alpine
BT_TEST_POSTGRES="Host=localhost;Port=55432;Username=postgres;Password=test" dotnet test

# Mutation testing of the engine (about a minute; HTML report in StrykerOutput/)
cd api/BusinessTwin.Engine.Tests && dotnet tool restore && dotnet stryker

# Frontend unit tests, with the coverage gate
cd web && npm test            # or npm run test:coverage

# End-to-end (starts the API and the built web app itself; needs the PostgreSQL container above)
cd web && npx playwright install chromium && npx playwright test     # report: npx playwright show-report

# Page speed (API on :5288 and `npx vite preview --port 4317` running)
cd web && npx lhci collect --config=lighthouserc.cjs && npx lhci assert --config=lighthouserc.cjs

# Load test (k6 installed, API on :5288 with RateLimiting__AuthPerMinute=100000)
k6 run -e API_URL=http://127.0.0.1:5288 perf/load-test.js
```

**Not run locally while setting this up:** the k6 load test, the ZAP scan, CodeQL and gitleaks run on GitHub's runners only. The scripts are written to their documented usage, but their first real run is the first CI run of this branch.

## Writing new tests

- **Engine change:** add a hand-worked case in `ReferenceCaseTests` (worked out in a comment) and, if the change adds a rule, a property in `PropertyTests`. Run Stryker: a new surviving mutant means the tests do not yet pin the change down.
- **New endpoint:** `AuthRequiredTests` covers it automatically. Add it to the public list only if it really is public. Add an ownership test if it reads owner data, and validation cases for its input.
- **New screen:** add it to `accessibility.spec.ts`, plus an e2e step if it is part of the owner journey.

## References

Grafana Labs. (n.d.). *Thresholds*. k6 documentation. Retrieved December 1, 2026, from https://grafana.com/docs/k6/latest/using-k6/thresholds/

Google. (n.d.). *Lighthouse performance scoring*. Chrome for Developers. Retrieved December 1, 2026, from https://developer.chrome.com/docs/lighthouse/performance/performance-scoring

Stryker Mutator. (n.d.). *What is mutation testing?* Retrieved December 1, 2026, from https://stryker-mutator.io/docs/

W3C. (2018). *Web Content Accessibility Guidelines (WCAG) 2.1*. https://www.w3.org/TR/WCAG21/
