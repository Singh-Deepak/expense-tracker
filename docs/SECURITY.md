# Security review

Reviewed in Phase 8. This records what was checked, what was found, what was changed, and what is left as a conscious decision. Every control below has an automated test unless noted.

## Summary

| Area | Status |
|---|---|
| Known vulnerable dependencies (NuGet, npm) | None reported (note: the NuGet check uses the configured feed's vulnerability data) |
| Dependency versions | Pinned to exact versions |
| Authentication and sessions | Hardened (see below) |
| Authorization and data isolation | Enforced on the server, regression-tested |
| Input handling | Validated; no injection found |
| Error handling | No internal details leak |
| Transport and headers | Hardened; production needs HTTPS (see checklist) |
| Abuse resistance | Rate limiting, request-size limit, lockout |
| Frontend | No dangerous APIs; one accepted risk (token in `localStorage`) |

## What was found and fixed

| # | Finding | Fix |
|---|---|---|
| 1 | No throttling of login and registration: password guessing and mass sign-ups were limited only by the per-account lockout | Per-IP rate limit on `/api/auth/login` and `/register` (10 per minute, configurable) and a per-user global limit (600 per minute). 429 with `Retry-After` |
| 2 | A request over the size limit produced a **500** instead of a client error (found by probing the real server, not by the in-memory tests) | `BadHttpRequestException` is now mapped to 413 or 400. Request bodies are capped at 1 MB |
| 3 | Login for an unknown email returned faster than for a wrong password, which can reveal which emails are registered | A throwaway hash check with the same cost runs for unknown emails. Measured: 105 ms vs 103 ms |
| 4 | Password hashing used Identity's default of 100,000 PBKDF2 iterations | 210,000 (OWASP guidance for PBKDF2-HMAC-SHA512). Old hashes upgrade automatically at the next login |
| 5 | JWT validation accepted any algorithm the key type allowed | Only HS256 is accepted. Tests prove `alg: none`, HS512 forgeries, wrong key, wrong issuer or audience, expired tokens and edited payloads are rejected |
| 6 | CORS: any value in `Cors:AllowedOrigins` was accepted, including `*`, paths and trailing slashes; all headers and methods were allowed | Origins are validated at startup (exact https origin, or http for localhost only). Only `Authorization` and `Content-Type` headers and `GET/POST/PUT/DELETE` are allowed |
| 7 | No security headers | `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `Permissions-Policy`, a deny-all `Content-Security-Policy` for the JSON API, `Cache-Control: no-store` on `/api`, and HSTS outside development. The `Server` header is hidden |
| 8 | A corrupted or hand-edited session in `localStorage` was trusted as-is | The stored session's shape is validated on load; anything invalid is discarded |
| 9 | Floating package versions (`10.*`) | Pinned |
| 10 | Brief database connection failures surfaced as errors (a problem for a serverless database that must wake up) | Automatic retry (3 attempts) |

## Controls that were already in place and re-verified

- **Every endpoint requires a login by default** (fallback authorization policy). A test lists all endpoints: only `POST /api/auth/login`, `POST /api/auth/register` and `GET /api/health` are anonymous, and every other endpoint answers 401 to an anonymous call.
- **Data isolation** is enforced in the service layer (`OwnedBy(userId)`), never from client input. Another user's expense or category is a 404, a foreign category id in an expense is a 400, and a `userId` in a request body is ignored. Covered by tests for expenses, categories, monthly and yearly summaries.
- **SQL injection:** all data access goes through Entity Framework (parameterised). Tests and a run against PostgreSQL confirm `' OR '1'='1` and `'; DROP TABLE` are plain text, and `%` and `_` in a search are literal characters.
- **Mass assignment:** requests use dedicated DTOs; ownership and timestamps are set by the server.
- **Passwords:** salted hashes only, with a strength policy, lockout after 5 failures (15 minutes), and the same message for unknown email and wrong password.
- **Secrets:** the JWT key and connection string come from user-secrets or environment variables, never from source. The JWT key length is validated at startup. `.gitignore` excludes local settings and `.env` files.
- **Errors:** unexpected exceptions return a generic problem response; details go to the server log only (tested with a fake exception containing a "password" and a stack trace).
- **Swagger** is available only in development.

## Accepted risks and conscious decisions

1. **The JWT is kept in `localStorage`.** Any script running on the site (XSS) could read it. Mitigations: Angular escapes template output, the code uses no `innerHTML`, `bypassSecurityTrust*` or `eval`, tokens expire after 60 minutes, and the deployment should send a Content-Security-Policy (below). The alternative, an httpOnly cookie, needs CSRF protection and a same-site deployment; it is a larger design change. Revisit if the app ever loads third-party scripts.
2. **No server-side token revocation (except for deleted accounts).** Tokens are stateless, so logout only discards the token in the browser; a stolen token works until it expires. The short lifetime limits this. The one exception: every request checks that the account still exists (cached for 30 seconds), so a deleted account's token stops working at once. There is no password-change feature yet; when it is added, include a security stamp check in token validation.
3. **Registration reveals whether an email is taken** (409). This is a usability trade-off; the rate limit slows enumeration.
4. **A locked account says so** ("Too many failed attempts"), which confirms the account exists. It also tells a real user why login fails.
5. **Email addresses are not verified.** Anyone can register any address. Add email confirmation before sending any email from the app.
6. **No per-user cap on the number of expenses.** Pages are limited to 100 rows and bodies to 1 MB; the monthly view returns all expenses of one month. A cap is easy to add if abuse appears.
7. **"Today" in the average-per-day calculation is the server's UTC date**, which can be a day off near midnight for users far from UTC.
8. **Rate limits are per server instance** (in memory). With several instances behind a load balancer each keeps its own counters.
9. **Deleting an account needs only a confirmation dialog, not the password.** A stolen token (see 1) could therefore delete the account and all its data, which cannot be undone. The user was told to export first, and a confirmation is shown, but if the app ever holds more sensitive data, ask for the password again (and add a short grace period).

## Export and account deletion

- **Export** (`GET /api/expenses/export`) reads only the caller's expenses, applies the same validated filters as the list, is limited to 10 requests per minute per user and to `Export:MaxRows` (50,000) rows, and returns a clear 400 when a filter matches more.
- **Spreadsheet formula injection:** a title such as `=HYPERLINK(...)` would run as a formula when a CSV is opened in Excel. In CSV, any user-typed text starting with `=`, `+`, `-`, `@`, tab or carriage return gets a leading `'`. In xlsx, text is stored as text cells, never as formulas. Covered by unit and integration tests.
- **Characters that are invalid in XML** (control characters) are removed from xlsx text so the file always opens.
- **Delete account** (`DELETE /api/auth/me`) takes the user from the token, never from the URL. It removes expenses, categories and the user in one database transaction, so a failure leaves nothing half-deleted; the old token is refused immediately and the email can be registered again. Only the user id is logged.

## Deployment checklist (Phase 9)

- [ ] Serve everything over **HTTPS** only. The platform's proxy should terminate TLS.
- [ ] Set `ForwardedHeaders__Enabled=true` **only** when the API is reachable solely through the platform's proxy (otherwise clients can forge their IP and dodge rate limits).
- [ ] Set environment variables (never commit them):
  - `ASPNETCORE_ENVIRONMENT=Production`
  - `ConnectionStrings__DefaultConnection` (use SSL, e.g. `SSL Mode=Require`)
  - `Jwt__SecretKey` (64+ random characters; generate a new one, do not reuse the development key)
  - `Cors__AllowedOrigins__0=https://<your-frontend-origin>` (exact origin, no trailing slash)
- [ ] Use a database user that is not a superuser. Run migrations with a separate, privileged step rather than at app startup. *(Done: `tools/db/create-app-role.sql` and the migration job in `.github/workflows/deploy.yml`; see `docs/DEPLOYMENT.md`.)*
- [ ] Set the frontend's production `apiUrl` in `src/environments/environment.ts` to the deployed API.
- [ ] Add a Content-Security-Policy to the frontend host, for example:
  `default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; connect-src 'self' https://<api-origin>; frame-ancestors 'none'; base-uri 'self'; form-action 'self'`
  (`'unsafe-inline'` for styles is needed by Angular's component styles. Disable inline critical CSS in the production build if you want to avoid inline event handlers, and test the policy on the deployed site.)
- [ ] Also send `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer` and `X-Frame-Options: DENY` from the frontend host.
- [ ] Confirm backups exist for the production database, and that the free tier's limits are understood.
- [ ] Re-run `dotnet list package --vulnerable --include-transitive` and `npm audit` before each release.

## How to re-check

```powershell
cd backend
dotnet test                                   # includes the security tests (SecurityTests, SecurityAbuseTests)
dotnet list package --vulnerable --include-transitive
cd ..\frontend\expense-tracker-web
npm audit
```
