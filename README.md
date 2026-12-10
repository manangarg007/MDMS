# Meter Data Management System (MDMS)

MDMS (Meter Data Management System) manages smart meters, readings, monthly bills, mock payments, usage alerts, and bulk meter commands. Customers see their own meters, Zone Admins manage their assigned zone, and Enterprise Admins have organisation-wide access.

## Architecture

| Compose service | Responsibility |
| --- | --- |
| `web` | ASP.NET Core MVC/Razor UI. It calls the API over HTTP at `http://api:8080`. |
| `api` | .NET REST API for authentication, scoped reads, and management writes. It stores data through EF Core and publishes bulk commands. |
| `worker` | Consumes bulk commands, simulates meter responses, and writes attempts, results, and batch status to PostgreSQL. |
| `postgres` | Persists MDMS data in the named `postgres_data` volume. |
| `rabbitmq` | Delivers commands from the API to the Worker and provides a local management UI. |

The separate React app in `Frontend/MDMS.React` also uses the REST API. Run it with Vite when needed.

## Prerequisites

- Docker Desktop or Docker Engine with the Compose plugin for the five-service stack
- .NET 10 SDK for tests and running the .NET projects directly
- PostgreSQL and RabbitMQ when running the API and Worker directly. Compose provides both.
- Node.js and npm for running React separately

`Frontend/MDMS.React` is the React single-page application. It uses the .NET API for application data, including development mailbox previews.

## Database, migrations, and seed data

The API uses `ConnectionStrings:DefaultConnection`. Keep your real connection string local. From PowerShell, set it for the API process before starting the API:

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=localhost;Port=5432;Database=mdms_db;Username=postgres;Password=<your-local-password>"
```

Create the database first if it does not exist. For example, with PostgreSQL command-line tools:

```powershell
createdb -U postgres mdms_db
```

In Development, API startup applies pending EF Core migrations and seeds the database. The seeder is idempotent, so it fills missing Phase 1 data on subsequent starts.

To apply pending migrations explicitly to an existing database, use the connection string above and run this from the repository root:

```powershell
dotnet ef database update --project Backend/MDMS.Infrastructure --startup-project Backend/MDMS.API
```

The `IntegrateAspNetCoreIdentity` migration adds the Identity role catalogue and links it to existing user profiles. Existing password hashes stay in `Users.PasswordHash`. A successful login with a legacy PBKDF2 hash upgrades that hash in place. The development seeder creates missing password hashes and preserves existing ones.

To add a migration after changing the EF model, install/use the EF tool and run this from the repository root:

```powershell
dotnet ef migrations add <MigrationName> --project Backend/MDMS.Infrastructure --startup-project Backend/MDMS.API --output-dir Persistence/Migrations
```

Do not commit real passwords, connection strings, API keys, or local configuration overrides. The checked-in appsettings templates contain placeholders only; use environment variables for local secrets.

## Run the React application

Start the API as described below, then open a second terminal in `Frontend/MDMS.React`:

```powershell
Set-Location Frontend/MDMS.React
npm ci
npm run dev
```

Copy [`Frontend/MDMS.React/.env.example`](Frontend/MDMS.React/.env.example) to `.env` in `Frontend/MDMS.React/` to override `VITE_BACKEND_API_BASE_URL` or `VITE_GOOGLE_MAPS_API_KEY` locally.

Vite serves the app at `http://localhost:5173`. The React app calls the API at `http://localhost:5000` by default. Set `VITE_BACKEND_API_BASE_URL` in a local `.env` file to use a different API URL. Optional map configuration uses `VITE_GOOGLE_MAPS_API_KEY`; the API-backed development mailbox is available at `/dev/mailbox`.

The Google Maps key is included in the browser bundle. Use a browser key restricted to the frontend's HTTP referrers and the required Maps JavaScript API; do not place a server credential in `VITE_GOOGLE_MAPS_API_KEY`. Razor reads the same kind of browser key from `GoogleMaps:ApiKey` (for local development, set `GoogleMaps__ApiKey`). Set `GoogleMaps__Enabled` to `false` in User Secrets to disable Google Maps; Razor then uses its OpenStreetMap fallback without sending the key to Google. It also falls back automatically when Google Maps is unavailable or rejects the key.

## Run the React, API, PostgreSQL, and reading simulator demo

This is the documented local demo path. No free-host deployment is configured: the simulator is a continuously running process that connects directly to the same PostgreSQL database as the API. Hosting it requires a host that supports both a persistent worker and database connectivity. The API applies migrations and seeds demo data in Development; start it once before the simulator so the database is initialized. The React app and API use the same routes and DTOs documented in [`docs/api-contract.md`](docs/api-contract.md). The Development API configuration already allows the React origin `http://localhost:5173`; for a different origin, set `Cors__AllowedOrigins__0` to that exact origin in the API terminal.

Keep PostgreSQL running with a database named `mdms_db`. Use three PowerShell terminals from the repository root.

**Terminal 1: API**

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=localhost;Port=5432;Database=mdms_db;Username=postgres;Password=<local-password>"
dotnet run --project Backend/MDMS.API --launch-profile http
```

The API listens on `http://localhost:5000`. Check it at `http://localhost:5000/api/health`.

**Terminal 2: React**

```powershell
Set-Location Frontend/MDMS.React
$env:VITE_BACKEND_API_BASE_URL = "http://localhost:5000"
npm ci # run once per checkout
npm run dev
```

Open `http://localhost:5173` and sign in with a seeded demo account.

**Terminal 3: live-reading simulator**

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=localhost;Port=5432;Database=mdms_db;Username=postgres;Password=<same-local-password>"
dotnet run --project Backend/MDMS.Simulator
```

The simulator writes readings directly to the same PostgreSQL database; the API must remain running for the React dashboard to read them. See [`Backend/MDMS.Simulator/README.md`](Backend/MDMS.Simulator/README.md) for timing and optional forced-spike/silence flags. Stop the simulator with **Ctrl+C**.

## Run the application

### SMTP with Docker Compose

The API can send onboarding and password-reset emails through an external SMTP provider. Add the following settings to your local root `.env`, replacing the example values with your provider's SMTP settings.

```dotenv
EMAIL_MODE=Both
EMAIL_SMTP_HOST=smtp.example.com
EMAIL_SMTP_PORT=587
EMAIL_ENABLE_SSL=true
EMAIL_FROM_ADDRESS=you@example.com
EMAIL_SMTP_USERNAME=you@example.com
EMAIL_SMTP_PASSWORD='your-smtp-password'
```

`Both` sends email and keeps development mailbox previews. Use `Smtp` for delivery only or `Mailbox` for previews only. Keep SMTP credentials in your local `.env`.

Apply the settings with `docker compose up -d --no-deps --force-recreate api`. Test delivery by requesting a password reset for an MDMS test account with an inbox you control. Compose uses your local Razor URL for email links, so open the message on the machine running MDMS.

### Run the API and Razor directly

Open two PowerShell terminals at the repository root. Start the API first:

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=localhost;Port=5432;Database=mdms_db;Username=postgres;Password=<your-local-password>"

# Optional: enable Gmail SMTP. Use a Google App Password, not your account password.
# Google App Passwords require 2-Step Verification. Replace the address in both settings.
$env:Email__Mode = "Both" # "Smtp" sends only by SMTP; "Both" also saves mailbox previews.
$env:Email__SmtpHost = "smtp.gmail.com"
$env:Email__SmtpPort = "587"
$env:Email__EnableSsl = "true"
$env:Email__FromAddress = "<your-gmail-address>"
$env:Email__SmtpUsername = "<your-gmail-address>"
$secureSmtpPassword = Read-Host "Google App Password" -AsSecureString
$env:Email__SmtpPassword = ([System.Net.NetworkCredential]::new("", $secureSmtpPassword)).Password -replace '\s', ''

dotnet run --project Backend/MDMS.API --launch-profile http
```

The API listens at `http://localhost:5000`. In Development, Swagger UI is at `http://localhost:5000/swagger`.
After stopping the API, remove its SMTP settings from the PowerShell session:

```powershell
"Email__Mode", "Email__SmtpHost", "Email__SmtpPort", "Email__EnableSsl", "Email__FromAddress", "Email__SmtpUsername", "Email__SmtpPassword" |
    ForEach-Object { Remove-Item "Env:$_" -ErrorAction SilentlyContinue }
Remove-Variable secureSmtpPassword -ErrorAction SilentlyContinue
```

In the second terminal, configure the Razor app to call the API:

```powershell
$env:ApiSettings__BaseUrl = "http://localhost:5000"
dotnet run --project Frontend/MDMS.Web --launch-profile http
```

The Razor app listens at `http://localhost:5057`. Sign in with a seeded account to test its role and access scope.

Configuration keys:

| Key | Used by | Purpose |
| --- | --- | --- |
| `ConnectionStrings:DefaultConnection` | API | PostgreSQL connection; provide locally through `ConnectionStrings__DefaultConnection`. |
| `Cors:AllowedOrigins` | API | Browser origins allowed by the API. The Razor server-side API clients do not require browser CORS. |
| `ApiSettings:BaseUrl` | Razor app | API base URL; override with `ApiSettings__BaseUrl`. |

## Run the Worker for bulk meter commands

Start PostgreSQL, RabbitMQ, and the API first. In a separate PowerShell window at the repository root, set both RabbitMQ credentials and the PostgreSQL connection string before starting the Worker:

```powershell
$env:RabbitMQ__UserName = "mdms_worker"
$env:RabbitMQ__Password = 'YOUR_MDMS_WORKER_PASSWORD'
$env:ConnectionStrings__DefaultConnection = 'Host=localhost;Port=5432;Database=mdms_db;Username=postgres;Password=YOUR_POSTGRES_PASSWORD'

dotnet run --project Backend/MDMS.Worker
```

Replace both password placeholders and use the same PostgreSQL database as the API. The API and Worker must use the same RabbitMQ broker, virtual host, exchange, queue, and routing key. The default broker address is `localhost:5672`. PowerShell environment variables are local to the terminal, so set them in the window that launches the Worker.

Look for `Consuming meter commands from mdms.meter.commands.queue` in the Worker log. Then open **Bulk Commands** at `http://localhost:5057/meter-commands` as a Zone Admin or Enterprise Admin and submit **Ping Meter** for an active meter. Stop the Worker with **Ctrl+C** before restarting it with different settings.

**Test a threshold alert.** With a development meter, set `METER_COMMAND_SIMULATED_CONSUMPTION_KWH=1000` in the Compose `.env` and run `docker compose up --build -d worker`. If running the Worker directly, set `MeterCommandExecution__SimulatedConsumptionKwh=1000` before startup. In Razor, submit **Request Latest Reading** for an active meter whose zone threshold is below 1,000 kWh. Refresh **Alerts** after the command succeeds and look for the meter's open **High consumption** alert. A repeat reading above the threshold leaves the existing open alert in place. The test persists simulated readings. Restore the default simulation value of `0.1` and restart the Worker when finished.

## Run the development stack with Docker Compose

From the repository root, copy [`.env.example`](.env.example) to `.env` if you do not already have one. It lists the PostgreSQL settings, RabbitMQ credentials, published ports, Worker attempt limit, and optional JWT signing key. Replace both password placeholders with local values. Use a PostgreSQL password without double quotes because Compose places it inside a quoted connection-string field.

```powershell
Copy-Item .env.example .env
# Edit .env before starting the stack.
docker compose up --build -d
docker compose ps
docker compose logs api worker
```

PostgreSQL and RabbitMQ must pass their health checks before Compose starts the API and Worker. The API runs in Development for this local stack, applies migrations, and seeds the PostgreSQL database before listening on HTTP. The `postgres_data` volume persists the database across `docker compose down`.

| Service | Default verification |
| --- | --- |
| Razor Web | Open `http://localhost:5057/login` and sign in with a seeded development account. The Web container calls `http://api:8080`. |
| API | Open `http://localhost:5000/api/health` for the health response or `http://localhost:5000/swagger` for Swagger. |
| RabbitMQ | Open `http://localhost:15672/` and sign in with the RabbitMQ account from `.env`. |
| PostgreSQL | Check health with `docker compose ps postgres` or run `docker compose exec postgres pg_isready`. |
| Worker | Run `docker compose logs worker` and look for `Consuming meter commands from mdms.meter.commands.queue`. |

Sign in to Razor as a Zone or Enterprise Admin and submit **Ping Meter** for an active meter under **Bulk Commands**. Confirm the command reaches **Succeeded**. PostgreSQL, RabbitMQ AMQP, and the Worker have no host ports. If the default HTTP ports are already in use, change `WEB_PORT`, `API_PORT`, or `RABBITMQ_MANAGEMENT_PORT` in `.env` and use those ports in the browser.

Stop or clean up the stack from the repository root:

```powershell
docker compose stop          # Stop containers and keep them available to restart.
docker compose down          # Remove containers and the network, preserving PostgreSQL data.
docker compose down --volumes # Reset the local stack and permanently delete its PostgreSQL data.
```

## Test accounts

Development API startup seeds these accounts. Use the development-only `DemoPassword` in [`MdmsSeedData.cs`](Backend/MDMS.Infrastructure/Persistence/Seed/MdmsSeedData.cs).

| Role | Email | Scope |
| --- | --- | --- |
| Enterprise Admin | `enterprise.admin@mdms.in` | All zones |
| Zone Admin | `zone.z01@mdms.in` | Zone Z01 |
| Customer (End-user) | `u001@customers.mdms.in` | Own meters, bills, and alerts |

## Run tests

```powershell
dotnet test
```

Run from the repository root. The xUnit tests use a fake Razorpay gateway and in-memory command storage. They run without PostgreSQL or RabbitMQ.

For the React SPA (`Frontend/MDMS.React`):

```powershell
Set-Location Frontend/MDMS.React
npm test       # Vitest + React Testing Library unit & component tests
npm run lint   # ESLint check
npm run build  # TypeScript check + Vite production bundle
```

### Frontend deployment (Vercel / Netlify)

1. Set the root/base directory to `Frontend/MDMS.React`.
2. Build command: `npm run build`, output directory: `dist`.
3. Configure `VITE_BACKEND_API_BASE_URL` (and optionally `VITE_GOOGLE_MAPS_API_KEY`) in the hosting environment, and allow the deployed frontend origin in the API's `Cors:AllowedOrigins`.
4. **Deployed URL**: Configure after deploying to Vercel or Netlify (e.g., `https://<your-mdms-app>.vercel.app`).

## Data & audit-log retention cleanup

[`scripts/retention-cleanup.ps1`](scripts/retention-cleanup.ps1) reads `DataRetentionDays` and `AuditLogRetentionDays` from `EnterpriseSettings` in PostgreSQL and deletes expired operational telemetry, notifications, mailbox previews, expired auth tokens, and old audit logs inside a single transaction while preserving master and billing records.

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=localhost;Port=5432;Database=mdms_db;Username=postgres;Password=<your-local-password>"

# Preview eligible row counts without deleting:
.\scripts\retention-cleanup.ps1 -DryRun

# Execute retention cleanup:
.\scripts\retention-cleanup.ps1
```

## Phase 3 tariff

| Monthly consumption band | Rate |
| --- | ---: |
| First 100 units | Rs 3.50 per unit |
| Next 100 units | Rs 4.80 per unit |
| Units above 200 | Rs 6.00 per unit |

The API reads the tariff from the `Billing` section of [`appsettings.json`](Backend/MDMS.API/appsettings.json). Add Rs 50 to the energy subtotal, apply 5% tax to energy plus the fixed charge, and round the bill total once to two decimal places. The bill is due on the 12th of the month after issuance. A new checkout charges one flat Rs 25 fee if the bill is still unpaid after its due date. For 256 units, the total is **Rs 1,276.80**, or **Rs 1,301.80** with the late fee.

New bills and fresh demo seed bills store their slab rates, billed units, energy charges, fixed charge, and tax. Bill details and PDFs show the stored breakdown. For historical bills without a stored breakdown, they show the current slab schedule as a reference and preserve the original bill amount.

## Folder structure

```text
Backend/
  MDMS.Domain/          Entities and domain enums
  MDMS.Application/     Use cases, DTOs, and persistence contracts
  MDMS.Documents/       Shared QuestPDF layouts for exports
  MDMS.Infrastructure/  EF Core, PostgreSQL, migrations, and seed data
  MDMS.API/             HTTP controllers, Swagger, and API startup
  MDMS.Worker/          RabbitMQ consumer and simulated meter commands
Frontend/
  MDMS.Web/             ASP.NET Core MVC/Razor pages, API clients, and shared UI
  MDMS.React/           React SPA backed by the .NET API
Tests/MDMS.Tests/       Automated tests
docker-compose.yml      Local five-service stack
```

The Razor request path is: **browser → MVC controller → typed API client → `ApiClientBase` → Backend endpoint → read service → EF Core/PostgreSQL**. Controllers map API DTOs into page/view models, and Razor views render shared tables, badges, charts, and feedback states.

## Zone Admin CSV imports

For meters and customers, call the matching `/api/meters/import/validate` or `/api/customers/import/validate` endpoint to get per-row validation errors before importing. The matching `/import/csv` route imports valid rows, skips invalid rows, and returns the existing `importedCount` and `skippedCount` response. Validation errors remain available from the validation route. The accepted rows are saved together in one database transaction: if the batch transaction fails, none of those accepted rows are committed. The request and response shapes are unchanged. Imports use the Zone Admin's assigned zone from authenticated claims; clients do not select a zone in CSV data.

## PDF exports

Bills, payment receipts, alert details, audit logs, and zone consumption reports use QuestPDF. The API and Razor default to the Community license for this project. Set `QUESTPDF_LICENSE` in Compose or `QuestPDF__License` when running directly. Choose the license your organisation qualifies for. [QuestPDF license guide](https://www.questpdf.com/license/guide.html)

## Known issues

- Razorpay checkout needs API-side test credentials. Tests use a fake gateway. Meter responses are simulated, and the development Compose stack uses mailbox previews for outbound email.
