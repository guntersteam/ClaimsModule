# Claims Module — Web (Angular)

Angular 22 SPA for FNOL intake and reserve management. The design and implementation are described in
[FRONTEND_IMPLEMENTATION.md](../../FRONTEND_IMPLEMENTATION.md).

## Run locally

1. Start the API on `http://localhost:5285` with a migrated database. See [DATABASE_DESIGN.md](../../DATABASE_DESIGN.md)
   §8 for `dotnet ef database update`. `appsettings.Development.json` enables mock sign-in.
2. Start the SPA; `/api` is proxied to the API (`proxy.conf.json`):

```powershell
npm ci; npm start
```

Open `http://localhost:4200` and sign in as one of the test users (handler, supervisor, manager).

## Checks

| Command | What it runs |
|---|---|
| `npm run lint` | angular-eslint |
| `npx ng test --watch=false` | Vitest unit, component and workflow tests (HTTP mocked) |
| `npx ng build --configuration production` | Production build with budgets |
| `npm run e2e` | Playwright end-to-end suite: creates a fresh SQL Server database, starts the API (with Hangfire) and the SPA on ports 5299/4299, drops the database afterwards |

End-to-end settings (environment variables):

| Variable | Default | Purpose |
|---|---|---|
| `E2E_SQL_SERVER` | `(localdb)\MSSQLLocalDB` | SQL Server instance for the throwaway database |
| `E2E_BROWSER_CHANNEL` | `msedge` | Installed browser to drive (`chrome`, or `chromium` after `npx playwright install chromium`) |
| `E2E_BASE_URL` | — | Run the same suite as a smoke test against a deployed app; no servers or database are started |

## Configuration

- **API base URL.** `src/environments/environment.ts` (`apiBaseUrl`, default `/api`).
- **Separate hosting (Azure Static Web Apps).** Point `apiBaseUrl` at the App Service and add the SPA origin to the
  API's `Cors:AllowedOrigins`.
