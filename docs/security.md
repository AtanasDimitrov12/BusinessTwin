# Security

How Business Twin protects owners' business figures and accounts, mapped to the OWASP Top 10:2025 (OWASP Foundation, 2025). Each control names the test that proves it works. A control without a test is listed as such.

## Threat model in one paragraph

The data is a salon's monthly figures and plans: commercially sensitive for one small business, not special-category personal data. The realistic attackers are another signed-in owner trying to read someone else's salon, a password guesser, a site that tricks a signed-in owner's browser into sending requests (CSRF), injected script (XSS), and a leaked database credential. Owners use phones and laptops, sometimes shared, so sessions must be visible and revocable.

## Controls

| Risk (OWASP 2025) | Control | Where | Proven by |
|---|---|---|---|
| A01 Broken access control | Every owner query goes through `OwnerScope`, filtered by the signed-in owner. Another owner's id answers 404, exactly like an id that does not exist | `Data/OwnerScope.cs` | `OwnershipTests` (read, change, run, delete, list, baseline, business). Removing the filter fails 22 tests (checked by deliberately breaking it) |
| A01 | Every endpoint requires sign-in except a fixed public list (register, login, health) | `[Authorize]`, `RequireAuthorization()` | `AuthRequiredTests` reads every endpoint from the running app, so a new endpoint without auth fails the build |
| A01 / A07 | Deleting the account asks for the password again | `Program.cs` (`DELETE /api/auth/account`) | `HardeningTests.Deleting_the_account_needs_the_password…`, e2e `account.spec.ts` |
| A02 Security misconfiguration | Security headers on every API response: `nosniff`, `X-Frame-Options: DENY`, CSP `default-src 'none'`, `Referrer-Policy: no-referrer`, `Cache-Control: no-store`, CORP; no `Server` header | `Infrastructure/RequestGuards.cs`, Kestrel options | `HardeningTests.Every_response_carries_the_security_headers` |
| A02 | Web app headers: a strict Content Security Policy (scripts only from the app's own origin, no framing, no plugins), HSTS, `nosniff`, `Referrer-Policy`, `Permissions-Policy`, COOP | `web/vercel.json` (also served by `vite preview`) | e2e `security.spec.ts` (headers, and an injected foreign script is blocked); every e2e test fails on a CSP violation; the hourly production monitor checks the headers are live |
| A02 | Identity endpoints the app does not use are switched off (404) and hidden from the API contract: bearer refresh, email confirmation, forgot/reset password (no email sender), 2FA setup, the built-in password/email change | `RequestGuards.cs` | `HardeningTests.Unused_identity_endpoints…`, `AuthRequiredTests` |
| A02 | OpenAPI document only in development; problem details without stack traces | `Program.cs` | `HardeningTests.Error_responses_do_not_leak_internals` |
| A03 Software supply chain | Dependabot update PRs (NuGet, npm, GitHub Actions, Docker); CI fails on known vulnerable NuGet packages and on high-severity npm advisories; lock files | `.github/dependabot.yml`, `ci.yml` | CI jobs `api`, `web` |
| A04 Cryptographic failures | HTTPS only in production (HSTS, HTTPS redirect, `X-Forwarded-Proto` from the proxy); TLS to the database required (`SSL Mode=Require`, channel binding); passwords hashed by ASP.NET Core Identity (PBKDF2); cookie encryption keys persisted in the database | `Program.cs`, `DatabaseConnection.cs` | `DatabaseConnectionTests` (TLS always required) |
| A05 Injection | EF Core parameterised queries only, no raw SQL; React escapes output, no `dangerouslySetInnerHTML`; CSP as a second line against XSS | — | CodeQL (`codeql.yml`) scans C# and TypeScript for injection and XSS sinks |
| A06 Insecure design | Money as `decimal` end to end; the browser never calculates; inputs validated twice (API and engine); missing JSON fields are errors, not silent zeros | `Contracts/*`, `Program.cs` JSON options | `ValidationTests` (30+ broken inputs), engine `EngineRuleTests`. The "missing field" check was added after `ValidationTests` found a baseline without wages being saved as €0 |
| A07 Authentication failures | Identity with a 10-character password policy; lockout after 5 wrong passwords for 15 minutes (sign-in, password change, account deletion all count); rate limits on sign-in, registration, password change, deletion (10 per minute per client) and on the whole API (300 per minute per owner); 429 with `Retry-After` | `Program.cs`, `Infrastructure/RateLimits.cs` | `HardeningTests.Five_wrong_passwords…`, `PasswordTests.Five_wrong_current_passwords…`, `RateLimitTests` |
| A07 | Session cookie `__Host-bt_session`: HttpOnly, Secure, SameSite=Strict, Path=/, no Domain; server-side sessions (owner sees and signs out devices); sign-out deletes the session so a copied cookie stops working; password change signs out other devices, reset signs out all; sign-in issues cookies only (no bearer tokens) | `Program.cs`, `SessionStore.cs`, `AppUserManager.cs` | `HardeningTests` (cookie flags, replay after sign-out, no bearer tokens), `SessionTests`, `PasswordTests`, e2e `auth.spec.ts` (page scripts cannot read the cookie) |
| A07 / CSRF | SameSite=Strict cookie, JSON-only bodies, and a `Sec-Fetch-Site` guard that refuses state-changing requests started by another site | `RequestGuards.cs` | `HardeningTests.A_state_changing_request_from_another_site…`. Disabling the guard fails 2 tests |
| A08 Integrity failures | CI on every push; generated API types checked against the contract; a migration must exist for every model change; secrets scan of the full history | `ci.yml`, `.gitleaks.toml` | CI jobs `api`, `web`, `secrets` |
| A09 Logging and alerting | One log line per request (route template, status, duration; no ids, bodies or IPs), warnings for slow requests and slow SQL, optional OTLP export; hourly production monitor that emails on failure | `Infrastructure/Observability.cs`, `monitor.yml` | see [monitoring.md](monitoring.md) |
| A10 Mishandling exceptional conditions | Engine rule violations become 400, edit conflicts 409, a request over 64 KB 413, malformed JSON 400, wrong content type 415; never a 500 for bad input | `InvalidScenarioHandler.cs`, `EditConflict.cs`, `RequestGuards.cs` | `ValidationTests`, `HardeningTests` |

## Database

- **Encrypted in transit and at rest:** TLS is required on every connection, and Neon encrypts storage (Neon, n.d.).
- **No secrets in the repository:** connection strings come from environment variables only. CI scans for committed secrets with gitleaks.
- **Inputs only:** results are recalculated on every request and never stored.
- **Deletion:** the owner can delete their business, or their whole account, with every row cascading away. `HardeningTests` checks that no orphaned rows are left behind.
- **Least privilege (optional, ready to use):** `api/db/least-privilege.sql` creates a role that can only read and write rows. It cannot change or drop tables, cannot change the migration history, and has a 15-second statement timeout. The script was tested against PostgreSQL 18: `SELECT`, `INSERT` and `DELETE` work, while `CREATE`, `ALTER`, `DROP` and writes to `__EFMigrationsHistory` are refused. To use it, run the migrations with the owner and the API with this role, as described in the script header. It is not switched on yet, because migrations then have to be applied by hand on each schema change.

## Accepted risks and limits

- **Registration says when an email is already taken.** That reveals which emails have an account. Hiding it needs email confirmation, which the PoC does not have (no email sender).
- **Rate limiting by IP trusts the first `X-Forwarded-For` entry.** Vercel overwrites that header with the visitor's IP. A caller who bypasses Vercel and calls Render directly can forge it, but that only moves them into another rate-limit bucket. The per-account lockout still applies.
- **The cookie encryption keys are stored unencrypted in the database.** Anyone with database access could forge session cookies. Neon's at-rest encryption and the access control on the database credential are the protection. Encrypting the keys with a certificate is the next step if the app holds real customer data.
- **The ZAP scan reports but does not fail CI.** Passive scan findings need a person to triage them.

## References

Neon. (n.d.). *Security overview*. Neon Docs. Retrieved December 1, 2026, from https://neon.com/docs/security/security-overview

OWASP Foundation. (2025). *OWASP Top 10:2025*. https://owasp.org/Top10/

OWASP Foundation. (n.d.). *Cross-Site Request Forgery prevention cheat sheet* (section "Fetch Metadata headers"). OWASP Cheat Sheet Series. Retrieved December 1, 2026, from https://cheatsheetseries.owasp.org/cheatsheets/Cross-Site_Request_Forgery_Prevention_Cheat_Sheet.html

Microsoft. (n.d.). *Rate limiting middleware in ASP.NET Core*. Microsoft Learn. Retrieved December 1, 2026, from https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit

MDN contributors. (n.d.). *Content Security Policy (CSP)*. MDN Web Docs. Retrieved December 1, 2026, from https://developer.mozilla.org/en-US/docs/Web/HTTP/Guides/CSP
