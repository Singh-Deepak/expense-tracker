# Expense Tracker

Multi-user personal expense tracker: Angular frontend + ASP.NET Core Web API.

## Structure

```
backend/    ASP.NET Core solution (Domain, Application, Infrastructure, API + tests)
frontend/   Angular app (expense-tracker-web)
docs/       Notes and deployment guides
```

## Database (local PostgreSQL, portable - no install or admin rights needed)

PostgreSQL 17 binaries live in `D:\DeeSuitcase\pgsql` and data in `D:\DeeSuitcase\pgdata` (both outside this folder).
The app connection string is stored in .NET user-secrets, never in a file:

```powershell
tools\db\start-db.ps1      # start the server (localhost:5432)
tools\db\stop-db.ps1       # stop it cleanly before shutting down
```

EF Core migrations (run from `backend`, `ASPNETCORE_ENVIRONMENT=Development` makes the tool read user-secrets):

```powershell
$env:ASPNETCORE_ENVIRONMENT='Development'
dotnet ef migrations add <Name> --project src\ExpenseTracker.Infrastructure --startup-project src\ExpenseTracker.API --output-dir Persistence\Migrations
dotnet ef database update --project src\ExpenseTracker.Infrastructure --startup-project src\ExpenseTracker.API
```

`docs\initial-create.sql` is the SQL generated for the first migration, for reference.

## Authentication

Endpoints: `POST /api/auth/register`, `POST /api/auth/login`, `GET /api/auth/me` (JWT bearer), `DELETE /api/auth/me` (permanently deletes the account, all expenses and all categories; 204; the old token stops working immediately). All other endpoints require a token by default (fallback authorization policy); opt out with `[AllowAnonymous]`.

The JWT signing key is a secret and is never committed. Set it once per machine (min 32 characters):

```powershell
cd backend
dotnet user-secrets set "Jwt:SecretKey" "<random 64+ character string>" --project src\ExpenseTracker.API
```

In production it comes from the `Jwt__SecretKey` environment variable (see the deployment phase).

## Expenses API

All endpoints require a JWT and only ever touch the caller's own data (other users' ids return 404).

| Method | Route | Notes |
|---|---|---|
| GET | `/api/expenses` | Query: `search`, `categoryId`, `dateFrom`, `dateTo` (yyyy-MM-dd, inclusive), `sortBy` (`date`\|`amount`), `sortDirection` (`asc`\|`desc`), `page`, `pageSize` (1-100) |
| GET | `/api/expenses/monthly` | Query: `year`, `month`, optional `categoryId`. Returns the month's total, count, category breakdown (whole month), daily breakdown (every day) and all expenses; category filter narrows everything except the category breakdown |
| GET | `/api/expenses/{id}` | |
| GET | `/api/expenses/export` | Same filters and sort as the list, no paging. `format=xlsx` (default, sheets "Expenses" and "By category") or `csv`. Downloads a file named `expenses-yyyyMMdd.xlsx/.csv`. 400 if more than `Export__MaxRows` rows match |
| POST | `/api/expenses` | 201 + the created expense |
| PUT | `/api/expenses/{id}` | Full update |
| DELETE | `/api/expenses/{id}` | 204 |
| GET | `/api/categories` | Your categories in your own order, each with `expenseCount` (every user gets their own copy of the 10 defaults at registration) |
| POST | `/api/categories` | `{ "name": "Pets" }`. 201, added at the end. Names are unique per user, ignoring case |
| PUT | `/api/categories/{id}` | `{ "name": "..." }` renames |
| DELETE | `/api/categories/{id}` | 204. 409 while expenses use it, or if it is your last category |
| PUT | `/api/categories/order` | `{ "categoryIds": [3, 1, 2] }`: the full list in the new order |
| GET | `/api/summary/monthly` | Query: `year`, `month`. Total, transaction count, top category, average per day, category + daily breakdowns, 5 recent transactions |
| GET | `/api/summary/yearly` | Query: `year`. Total, highest/lowest month, average per month, 12-month breakdown, category breakdown |

Summary rules: "average per day" divides by the days elapsed so far for the current month (the full month for past months). Highest month, lowest month and "average per month" only consider months that have at least one expense.

## Frontend layout and UX

- **Shell:** fixed top bar (logo, current page title, user menu) and a sidebar. The menu button hides and shows the sidebar. From 992 px it collapses the sidebar so the content uses the full width (remembered in `localStorage`); below that it opens a slide-in drawer (Escape, backdrop or navigating closes it).
- **Page titles** come from the `title` of each route in `app.routes.ts` and drive both the browser tab and the top bar. `/summary` reuses the dashboard component, opened on the yearly view.
- **Loading:** a thin top bar for any running request (`loadingInterceptor`), skeleton placeholders for first loads.
- **Errors:** `getErrorMessage` turns failures into friendly text (network down, 5xx, API detail). Failed loads show an alert with *Try again*. Unexpected errors land in `GlobalErrorHandler` and show a toast. `ToastService` is also used for success messages.
- **Theme:** Bootstrap's CSS variables are overridden in `src/styles.scss`; change the primary colour there.

## Testing

```powershell
cd backend; dotnet test                       # unit + API integration tests (in-memory database, no setup needed)
cd frontend\expense-tracker-web; npm test     # Angular unit and component tests
```

Backend line coverage is about 99% and frontend about 97%. The security-focused tests are `SecurityTests` and `SecurityAbuseTests`; the findings and decisions of the security review are in [docs/SECURITY.md](docs/SECURITY.md).

## Configuration reference (backend)

| Setting (environment variable form) | Default | Purpose |
|---|---|---|
| `ConnectionStrings__DefaultConnection` | none (required) | PostgreSQL connection string |
| `Jwt__SecretKey` | none (required, 32+ chars) | Signing key for tokens |
| `Jwt__ExpiryMinutes` | 60 | Token lifetime |
| `Cors__AllowedOrigins__0` | none | Exact origin of the frontend, e.g. `https://app.example.com` |
| `RateLimiting__Auth__PermitLimit` / `WindowSeconds` | 10 / 60 | Login and registration attempts per IP |
| `RateLimiting__Global__PermitLimit` | 600 | Requests per minute per user (or per IP when anonymous) |
| `RateLimiting__Export__PermitLimit` | 10 | Exports per minute per user |
| `Export__MaxRows` | 50000 | Largest number of expenses one export may contain |
| `Identity__PasswordHashIterations` | 210000 | PBKDF2 iterations for new password hashes |
| `ForwardedHeaders__Enabled` | false | Trust `X-Forwarded-For/Proto` from the hosting proxy (only behind one) |

## Deployment

Free hosting: GitHub Pages (site), Render (API in Docker, `backend\Dockerfile`, `render.yaml`) and Neon (PostgreSQL). Pushing to `main` runs the tests, migrates the database, deploys the API and publishes the site (`.github/workflows`). Step-by-step setup, the personal-laptop workflow and rollback are in [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md). `tools/db/create-app-role.sql` creates the restricted database user the deployed API runs as.

## Run locally

Backend (Swagger at https://localhost:7247/swagger):

```powershell
cd backend
dotnet run --project src\ExpenseTracker.API --launch-profile https
```

Frontend (http://localhost:4200):

```powershell
cd frontend\expense-tracker-web
npm install
npm start
```

## Test

```powershell
cd backend; dotnet test
cd frontend\expense-tracker-web; npm test
```
