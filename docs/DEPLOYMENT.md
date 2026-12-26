# Deployment and daily workflow

Everything here is free: **GitHub** (code, tests, hosting of the website), **Render** (the API) and **Neon** (the database).

```
Browser -> https://<you>.github.io/<repo>/   (Angular site, GitHub Pages)
        -> https://<service>.onrender.com/api (ASP.NET Core in Docker, Render)
        -> Neon PostgreSQL (SSL)
```

What happens when you merge to `main` (`.github/workflows/deploy.yml`):
1. Backend and frontend tests run (`ci.yml`).
2. The database migration is applied to Neon (with the owner account).
3. Render is told to deploy the new API (a deploy hook).
4. The website is built and published to GitHub Pages in parallel.

If any test fails, nothing is published.

Pull requests run only the tests (`ci.yml`).

---

## Part 1 - One-time setup (you can do all of it from the office laptop)

> The repository must be **public** for free GitHub Pages. Never commit passwords, keys or real data. Check your employer's policy on publishing this code before you start.

### 1. Create the GitHub repository (browser)
1. Sign in to your **personal** GitHub account in the browser.
2. New repository, name for example `expense-tracker`, **Public**, do **not** add a README, .gitignore or licence (it must be empty).
3. Settings (your profile) > Developer settings > Personal access tokens > **Fine-grained tokens** > Generate:
   - Repository access: *Only select repositories* > your new repo.
   - Permissions: **Contents: Read and write**, **Workflows: Read and write** (Metadata is added automatically).
   - Short expiry (30 days is fine). Copy the token once; it is shown only once.

### 2. Push the code without touching your office identity
Everything is set **per repository** (never `--global`), so your office Git login and email stay untouched. Replace the placeholders.

```powershell
cd D:\DeeSuitcase\ExpenseTracker
git init -b main
git config user.name  "Your Name"
git config user.email "<numeric-id>+<username>@users.noreply.github.com"   # GitHub > Settings > Emails shows it
git config credential.helper ""                                            # do not use the office credential store
git add .
git status                      # READ this list: no bin/obj/node_modules/dist, no passwords, nothing from pgdata/pgbackup
git commit -m "Initial commit"
git log -1 --format="%an <%ae>"  # must show your personal name and noreply address
git remote add origin https://github.com/<username>/expense-tracker.git
git push -u origin main         # Username: your GitHub username. Password: paste the token.
```

Afterwards delete the token in GitHub (or let it expire). Create a new one when you need to push again. If the office network blocks pushes to GitHub, do this part from your personal laptop instead (copy the folder without `node_modules`, `bin`, `obj`).

### 3. Neon database
1. https://neon.tech > sign up (a personal email) > create a project (choose a region near you).
2. Connection details: copy host, database (default `neondb`), owner user and password.
3. Create the restricted user the API will use. The portable PostgreSQL you already have contains `psql`:
   ```powershell
   D:\DeeSuitcase\pgsql\bin\psql.exe "postgresql://<owner>:<owner-password>@<host>/neondb?sslmode=require" `
     -v app_password="<new strong password>" -f tools\db\create-app-role.sql
   ```
   This creates `expense_app_prod`, which can only read and write rows (it cannot drop tables or change the schema).
4. Write down two connection strings in this format (these are .NET format, not URLs):
   - **Owner** (migrations only, goes into GitHub): `Host=<direct host>;Database=neondb;Username=<owner>;Password=<owner password>;SSL Mode=Require`
   - **App** (goes into Render): `Host=<host>;Database=neondb;Username=expense_app_prod;Password=<app password>;SSL Mode=Require;Timeout=30`
   
   For the owner string use the **direct** host; for the app string either host works (the `-pooler` one is fine).

### 4. Render (the API)
1. https://render.com > sign up with GitHub (a personal one) > **New > Blueprint** > pick the repository. Render reads `render.yaml`.
2. It asks for the three secret values:
   - `ConnectionStrings__DefaultConnection`: the **App** string above.
   - `Jwt__SecretKey`: a new random key. Generate it with
     `[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))`
   - `Cors__AllowedOrigins__0`: `https://<username>.github.io` (the origin only: no path, no trailing slash).
3. After the first deploy note the service URL (`https://expense-tracker-api-xxxx.onrender.com`). Open `<URL>/api/health`; it should answer `Healthy` (the first call after a sleep takes up to a minute).
4. Service > Settings > **Deploy Hook**: copy the URL (keep it secret).

### 5. GitHub settings
Repository > Settings:
- **Pages** > Build and deployment > Source: **GitHub Actions**.
- **Secrets and variables > Actions > Secrets**: `MIGRATION_CONNECTION_STRING` (the Owner string) and `RENDER_DEPLOY_HOOK_URL` (the hook).
- **Secrets and variables > Actions > Variables**: `API_URL` = `https://<service>.onrender.com/api`.

### 6. First release and smoke test
1. Actions tab > **Deploy** > Run workflow (or push any commit to `main`). All three jobs should turn green.
2. Open `https://<username>.github.io/expense-tracker/`. The first request may show "Waking up the server" for up to a minute.
3. Register, add an expense, filter, export to Excel and CSV, delete the test account.
4. Reload on a page like `/expenses` (should not give a 404).

If the site loads but every call fails, the cause is almost always `Cors__AllowedOrigins__0` (wrong origin) or `API_URL` (missing `/api`).

---

## Part 2 - Changing the app from your personal laptop

### One-time setup on the personal laptop
Install: Git, **.NET SDK 10** (version in `backend/global.json`), **Node 24**, VS Code. Then:

```powershell
git clone https://github.com/<username>/expense-tracker.git
cd expense-tracker\frontend\expense-tracker-web; npm ci
cd ..\..\backend; dotnet tool restore
```

Local database (pick one):
- A free **Neon branch/second project** called `dev`, or
- PostgreSQL installed locally.

Create the local settings (they live on the machine, never in Git):
```powershell
cd backend
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=...;Database=...;Username=...;Password=..." --project src\ExpenseTracker.API
dotnet user-secrets set "Jwt:SecretKey" "<random 64+ characters>" --project src\ExpenseTracker.API
dotnet ef database update --project src\ExpenseTracker.Infrastructure --startup-project src\ExpenseTracker.API
```
Run: `dotnet run --project src\ExpenseTracker.API` and, in the frontend folder, `npm start`.

### Making and publishing a change
```powershell
git switch main; git pull
git switch -c feature/short-name
# ...edit, run the app...
dotnet test backend\ExpenseTracker.sln             # backend tests
cd frontend\expense-tracker-web; npm test -- --no-watch; cd ..\..
git add .; git commit -m "What and why"
git push -u origin feature/short-name
```
Open the pull request on GitHub. The **CI** checks run there. When they are green, click **Merge**. The **Deploy** workflow then publishes everything automatically; watch it in the Actions tab.

Optional but recommended: Settings > Branches > protect `main` (require the CI checks and a pull request).

### Database changes
Add an EF Core migration in the same pull request:
```powershell
cd backend
dotnet ef migrations add WhatChanged --project src\ExpenseTracker.Infrastructure --startup-project src\ExpenseTracker.API
```
The deploy workflow applies it to Neon **before** the new API starts. The old API keeps running against the new schema for a moment, so make migrations backward compatible: *add* columns/tables first; remove or rename something in a later release once nothing uses it.

### Rolling back
- Code: on GitHub open the merged pull request > **Revert**, and merge the revert. It redeploys the previous behaviour.
- API only: Render > service > Events/Deploys > **Rollback** to a previous deploy.
- Data: Neon keeps a short history on the free plan (restore from the project's Restore page); see backups below.

### Small edits without any setup
Press `.` on the repository page (github.dev) to edit in the browser, then commit to a branch and open a pull request.

---

## Operations

- **Cold starts:** Render's free service sleeps after about 15 minutes without traffic; the first request takes up to a minute. The site shows a "Waking up the server" notice. Neon also sleeps when idle, but wakes within a second or two.
- **Backups:** the free Neon plan keeps only a short restore window. Take your own copy now and then:
  `D:\DeeSuitcase\pgsql\bin\pg_dump.exe "postgresql://<owner>:<password>@<host>/neondb?sslmode=require" -f expense-backup.sql`
  Store it somewhere private (it contains user data and password hashes).
- **Secret rotation:** changing `Jwt__SecretKey` in Render signs every user out. Changing the app password means updating the role (`ALTER ROLE expense_app_prod PASSWORD '...'`) and Render's connection string.
- **Logs:** Render > service > Logs. Only user ids are logged, never emails or passwords.
- **Limits to know:** free tiers have monthly hour/storage/compute limits and can change; the app has no paid dependency.
- **Not done (optional hardening):** a Content-Security-Policy and extra response headers for the website. GitHub Pages cannot send custom headers; a `<meta>` CSP is possible but cannot be fully tested without a browser here. If you want that, put the site behind Cloudflare Pages instead and use the header list in `docs/SECURITY.md`.
