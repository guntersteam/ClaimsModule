# Claims Module

Insurance claims management: FNOL intake, claim lifecycle, reserves with approval workflow, documents and audit trail.

- **Backend:** ASP.NET Core 9 API, EF Core 9 + SQL Server, Hangfire, JWT
- **Frontend:** Angular 22 + Angular Material
- **Hosting:** Azure App Service, Static Web Apps, Azure SQL, Blob Storage, Key Vault

More details: [ARCHITECTURE.md](ARCHITECTURE.md),
## 1. Prerequisites

- .NET SDK **9.0.300+** (see `global.json`)
- Node.js **22+** and npm 11
- SQL Server — LocalDB (default), SQL Server Express/Developer or Docker
- Optional: Azure CLI, Azurite

## 2. Local setup

```powershell
# 1. Restore tools and packages
dotnet tool restore
dotnet restore

# 2. Create the database (LocalDB by default)
dotnet ef database update --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.Persistence

# 3. Store uploaded files on disk instead of Azure Blob
dotnet user-secrets set "Storage:Provider" "LocalFileSystem" --project src/ClaimsModule.API

# 4. Run the API -> http://localhost:5285/swagger
dotnet run --project src/ClaimsModule.API --launch-profile http
```

In a second terminal:

```powershell
cd src/ClaimsModule.Web
npm ci
npm start   # http://localhost:4200, /api is proxied to the API
```

Sign in with a test user: `hannah.handler` (Handler), `sam.supervisor` (Supervisor), `mia.manager` (Manager).

Tests: `dotnet test` (backend), `npx ng test --watch=false` (frontend).

## 3. Configuration

Locally use `appsettings.Development.json` or `dotnet user-secrets`. In Azure use App Service settings with `__`
instead of `:` (e.g. `Auth__Jwt__SigningKey`).

| Key | Example | Required |
|---|---|---|
| `ConnectionStrings:ClaimsDb` | `Server=(localdb)\MSSQLLocalDB;Database=ClaimsModule;Trusted_Connection=True;TrustServerCertificate=True` | Yes |
| `Auth:Jwt:SigningKey` | any random string, 32+ characters | Yes |
| `Auth:MockLoginEnabled` | `true` | For test sign-in |
| `Cors:AllowedOrigins` | `["https://<app>.azurestaticapps.net"]` | In Azure |
| `Storage:Provider` | `AzureBlob` or `LocalFileSystem` | Yes |
| `Storage:AzureBlob:ConnectionString` | `DefaultEndpointsProtocol=https;AccountName=claimsstorage;AccountKey=...` | For `AzureBlob` |
| `Storage:AzureBlob:ContainerName` | `claim-documents` | No |
| `Storage:LocalFileSystem:SigningKey` | any random string, 32+ characters | For `LocalFileSystem` |
| `Hangfire:DashboardEnabled` / `DashboardUsername` / `DashboardPassword` | `true` / `admin` / `...` | No |
| `Swagger:Enabled` | `true` | No (always on in Development) |
| `AutoMapper:LicenseKey` | `<license key>` | No |

Frontend API URL: `src/ClaimsModule.Web/src/environments/environment.prod.ts` → `apiBaseUrl`.

## 4. Database migrations

```powershell
# Apply migrations (uses ConnectionStrings__ClaimsDb env variable, or LocalDB if not set)
$env:ConnectionStrings__ClaimsDb = "<connection string>"
dotnet ef database update --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.Persistence

# Add a new migration
dotnet ef migrations add <Name> --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.Persistence
```

Reference data (5 policies and 10 cause-of-loss codes) is seeded by the migrations via `HasData`
([SeedData.cs](src/ClaimsModule.Persistence/Seed/SeedData.cs)) — no separate step is needed.

## 5. Azure deployment

Resource group **`claims-app`**:

| Resource | Type | Purpose |
|---|---|---|
| `claims-app-backend` | App Service | API + Hangfire background jobs |
| `ASP-claimsapp-841b` | App Service plan (Linux) | Compute for the API |
| `claims-module-web` | Static Web App | Angular frontend |
| `claims-db-sql-server` | SQL Server | Azure SQL logical server |
| `free-sql-db-8750433` | SQL Database | Application database |
| `claimsstorage` | Storage account | Claim documents (container `claim-documents`) |
| `claims-module-kv` | Key Vault | Secrets (connection strings, JWT key) |

**How it is deployed:** the GitHub Actions workflow [deploy.yml](.github/workflows/deploy.yml) runs on every push to
`main`:

1. Builds the API and an EF migrations bundle.
2. Applies migrations to Azure SQL.
3. Deploys the API to `claims-app-backend`.
4. Builds Angular and deploys it to `claims-module-web`.

**To reproduce:**

1. Create the resources above in the Azure Portal (or with Azure CLI).
2. Put secrets in Key Vault and set the App Service settings from [section 3](#3-configuration).
3. Add the frontend URL to `Cors:AllowedOrigins` and the API URL to `environment.prod.ts`.
4. Add GitHub secrets: `AZURE_CREDENTIALS` (service principal), `SQL_CONNECTION` (DB connection string),
   `SWA_TOKEN` (Static Web App deployment token).
5. Push to `main` or run the **Deploy** workflow manually.

## 6. Features

- **Sign-in** — test users with roles Handler / Supervisor / Manager (JWT).
- **Claims list** — filters, search, pagination.
- **FNOL intake** — step-by-step form: policy, loss details, parties, risk objects, initial reserve.
- **Claim lifecycle** — statuses Draft → Open → Under Investigation → Pending Payment → Closed, plus Withdrawn / Reopened.
- **Reserves** — add / adjust / reverse with approval limits (auto up to 10,000, Supervisor up to 100,000, Manager above).
- **GL posting** — approved reserves are posted to a simulated General Ledger by a background job.
- **Documents** — upload and download (Azure Blob or local disk).
- **Audit log** — history of all changes for each claim.
- **SLA monitoring** — flags claims without updates for 48 hours.
