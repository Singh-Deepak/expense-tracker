# Step-by-step guide: change the app and publish it

Easy-language reference. Use it from your computer.

Your live app:

| Part | Where | Address |
|---|---|---|
| Website | GitHub Pages | https://singh-deepak.github.io/expense-tracker/ |
| API | Render | https://expense-tracker-api-4fez.onrender.com |
| Database | Neon | (private, in the Neon dashboard) |
| Code | GitHub | https://github.com/Singh-Deepak/expense-tracker |

**Short answer: for normal changes you do NOT touch Render or Neon.** You change code, push it to GitHub, and GitHub does the rest by itself. See "When do I need Render or Neon?" at the end.

---

## 1. How to check that the API is healthy

1. Open this in any browser:
   https://expense-tracker-api-4fez.onrender.com/api/health
2. You should see: `{"status":"Healthy","timestampUtc":"..."}`
3. The first call after a quiet period (about 15 minutes) can take up to **a minute**. That is normal on the free plan. Wait and refresh.

The main address without `/api/health` shows a blank page. That is normal: the API only answers on `/api/...`.

Quick check from PowerShell:
```powershell
curl.exe -i https://expense-tracker-api-4fez.onrender.com/api/health
```
`HTTP/1.1 200 OK` means it works.

If it does not work: Render dashboard > `expense-tracker-api` > **Logs**.

---

## 2. One-time setup on a new development machine

Install these (all free):
1. **Git**: https://git-scm.com
2. **.NET SDK 10**: https://dotnet.microsoft.com/download
3. **Node.js 24**: https://nodejs.org
4. **VS Code**: https://code.visualstudio.com
5. A local database. Pick one:
   - **Easiest:** install PostgreSQL 17 from https://www.postgresql.org/download/ (remember the admin password you choose), or
   - Create a second free Neon project called `expense-tracker-dev` and use its connection details.

Check the tools:
```powershell
git --version
dotnet --version
node --version
```

### 2.1 Tell Git who you are (only for this project)
```powershell
git config --global user.name "YOUR_GITHUB_NAME"
git config --global user.email "YOUR_GITHUB_NOREPLY_EMAIL"
```
Use the noreply email, because your GitHub account hides your real email. If you use a shared computer, leave out `--global` and run the commands inside the project folder instead.

### 2.2 Download (clone) the code
```powershell
cd C:\path\to\your-projects
git clone https://github.com/Singh-Deepak/expense-tracker.git
cd expense-tracker
```
The first push will ask you to sign in to GitHub. Use an account with write access to the repository. If it asks for a password, use a **fine-grained access token** (GitHub > Settings > Developer settings > Personal access tokens > Fine-grained tokens, only this repository, **Contents: Read and write** and **Workflows: Read and write**).

### 2.3 Install the project packages
```powershell
cd frontend\expense-tracker-web
npm ci
cd ..\..\backend
dotnet tool restore
dotnet restore
cd ..
```

### 2.4 Local settings (keep them on your development machine, never commit them to GitHub)
Replace the values with your own database details:
```powershell
cd backend
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=expense_tracker_dev;Username=postgres;Password=YOUR_DB_PASSWORD" --project src\ExpenseTracker.API
dotnet user-secrets set "Jwt:SecretKey" "any-long-random-text-of-at-least-64-characters-0123456789-abcdefghijklmnop" --project src\ExpenseTracker.API
```
Create the tables in your local database:
```powershell
dotnet ef database update --project src\ExpenseTracker.Infrastructure --startup-project src\ExpenseTracker.API
cd ..
```
(Create the empty database first if it does not exist: `createdb expense_tracker_dev`, or use pgAdmin.)

### 2.5 Run the app on your development machine
Terminal 1 (API):
```powershell
cd backend
dotnet run --project src\ExpenseTracker.API
```
Terminal 2 (website):
```powershell
cd frontend\expense-tracker-web
npm start
```
Open http://localhost:4200. The API prints its address (the website expects `https://localhost:7247`).

---

## 3. Every time you want to make a change

Open a terminal in the repository folder for the commands below. Adjust paths if your project is stored somewhere else.

### Step 1: get the latest code
```powershell
git switch main
git pull
```

### Step 2: make a branch for your change
A branch is a safe copy to work in. Pick a short name:
```powershell
git switch -c feature/my-change
```

### Step 3: edit the code
Open the folder in VS Code (`code .`) and change what you need.
- Website code: `frontend\expense-tracker-web\src\app\...`
- API code: `backend\src\...`

Run both apps (section 2.5) and try your change in the browser.

### Step 4: run the tests
```powershell
cd backend
dotnet test ExpenseTracker.sln
cd ..\frontend\expense-tracker-web
npm test -- --no-watch
cd ..\..
```
Everything must pass. GitHub runs the same tests later and blocks a broken release.

### Step 5: save (commit) your change
```powershell
git status
git add .
git commit -m "Short description of what you changed and why"
```
Look at `git status` first. You should only see files you changed. If you see anything like a password file, do not add it.

### Step 6: upload (push) the branch
```powershell
git push -u origin feature/my-change
```

### Step 7: open a pull request on GitHub
1. Open https://github.com/Singh-Deepak/expense-tracker. A yellow bar offers **Compare & pull request**. Click it.
2. Check the description, then click **Create pull request**.
3. Wait for the checks (the **CI** tests). Green tick = good. Red cross = click **Details**, read the error, fix it on your development machine, commit and push again; the checks rerun.

### Step 8: merge = publish
1. When the checks are green, click **Merge pull request**, then **Confirm merge**.
2. Open the **Actions** tab. A **Deploy** run starts by itself. It does this in order:
   1. runs all tests again,
   2. updates the database tables in Neon (only if you added a migration),
   3. tells Render to deploy the new API,
   4. builds and publishes the website on GitHub Pages.
3. When all jobs are green, your change is live.
4. Open the website and press **Ctrl+F5** (hard refresh) to skip the browser's old copy.

### Step 9: clean up
```powershell
git switch main
git pull
git branch -d feature/my-change
```

**Tiny change shortcut:** push straight to `main` instead of using a branch (the same Deploy runs). Only do this for very small, safe edits.

---

## 4. If you changed the database (new table or column)

Do this in addition to the steps above, **before step 5**:

```powershell
cd backend
dotnet ef migrations add NameOfChange --project src\ExpenseTracker.Infrastructure --startup-project src\ExpenseTracker.API
dotnet ef database update --project src\ExpenseTracker.Infrastructure --startup-project src\ExpenseTracker.API
cd ..
```
- The first command creates a migration file (commit it, it is part of the code).
- The second updates your **local** database so you can try it.
- When you merge, the Deploy workflow applies the same migration to **Neon** automatically. You do not run anything on Neon yourself.

Safe rule: **add** columns/tables first. Do not remove or rename something in the same release as the code that stopped using it. Do that in a later release.

---

## 5. When do I need Render or Neon?

| Situation | Do you touch Render / Neon? |
|---|---|
| Change website or API code | **No.** Push and merge. |
| Add a table or column | **No.** The migration runs on Neon by itself. |
| Add a **new setting** the API reads (for example a new `Export__Something`) | **Yes, Render:** service > **Environment** > add the variable > Save (it redeploys). |
| Change the website address (new domain) | **Yes, Render:** update `Cors__AllowedOrigins__0`. |
| Change the API address | **Yes, GitHub:** Settings > Secrets and variables > Actions > Variables > edit `API_URL`. |
| Rotate secrets (new `Jwt__SecretKey`) | **Yes, Render:** edit the variable. Everyone is signed out. |
| Change the database password | **Yes:** Neon (reset it), then update the Render connection string, or GitHub secret `MIGRATION_CONNECTION_STRING` for the owner account. |

Where things live:
- **GitHub** repo > Settings > Secrets and variables > Actions: `MIGRATION_CONNECTION_STRING`, `RENDER_DEPLOY_HOOK_URL`, variable `API_URL`.
- **Render** service > Environment: `ConnectionStrings__DefaultConnection`, `Jwt__SecretKey`, `Cors__AllowedOrigins__0`, `ForwardedHeaders__Enabled`.

---

## 6. Undo a bad release

- **Easiest:** on GitHub open the merged pull request > **Revert** > merge the new revert pull request. The Deploy workflow republishes the old behaviour.
- **API only, quick:** Render > service > **Events** > pick an earlier successful deploy > **Rollback**.
- **Data:** Neon keeps a short history on the free plan (project > **Restore**). Also take your own backup now and then:
  ```powershell
  pg_dump "postgresql://OWNER:PASSWORD@HOST/neondb?sslmode=require" -f expense-backup.sql
  ```
  Keep that file private: it holds user data.

---

## 7. Common problems

| Problem | What to do |
|---|---|
| Website loads but nothing works | Press Ctrl+F5. Check `API_URL` (must end with `/api`) and Render's `Cors__AllowedOrigins__0` (must be exactly `https://singh-deepak.github.io`). |
| "Waking up the server" for a while | Normal on the free plan after quiet time. Wait up to a minute. |
| Deploy job red at **test** | A test fails. Click the red step, fix the code, push again. |
| Deploy job red at **Apply migrations** | Check the GitHub secret `MIGRATION_CONNECTION_STRING` (direct host without `-pooler`, `SSL Mode=Require`). |
| Pages job red | Check the variable `API_URL`, and that Settings > Pages > Source is **GitHub Actions**. |
| `git push` rejected for private email | Use the noreply email (section 2.1), then `git commit --amend --reset-author --no-edit` and push again. |
| `git push` asks for a password | Paste a fine-grained access token (section 2.2), not your GitHub password. |
| A secret got committed by mistake | Do **not** just delete the file. Change that secret everywhere first (Neon/Render), then tell me and I will help clean the history. |

---

## 8. Golden rules

1. **Never** put passwords, keys or connection strings in the code. Keep them in Render, GitHub Secrets, or `dotnet user-secrets` on your development machine.
2. The repository is **public**: anyone can read the code.
3. Always run the tests before you push.
4. Small changes, often, are easier to fix than big ones.
