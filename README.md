# Meter Data Management System (MDMS)

MDMS is a meter data application with a React SPA in `Frontend/MDMS.React` and an ASP.NET Core MVC/Razor frontend in `Frontend/MDMS.Web`. Both frontends use the REST API in `Backend/MDMS.API`, which reads PostgreSQL data through EF Core.

## Prerequisites

- .NET 10 SDK
- PostgreSQL 14 or later and a local database (the examples below use `mdms_db`)
- Git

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
npm ci
npm run dev
```

Vite serves the app at `http://localhost:5173`. The React app calls the API at `http://localhost:5000` by default. Set `VITE_BACKEND_API_BASE_URL` in a local `.env` file to use a different API URL. Optional map configuration uses `VITE_GOOGLE_MAPS_API_KEY`; the API-backed development mailbox is available at `/dev/mailbox`.

The Google Maps key is included in the browser bundle. Use a browser key restricted to the frontend's HTTP referrers and the required Maps JavaScript API; do not place a server credential in `VITE_GOOGLE_MAPS_API_KEY`. Razor reads the same kind of browser key from `GoogleMaps:ApiKey` (for local development, set `GoogleMaps__ApiKey`). Set `GoogleMaps__Enabled` to `false` in User Secrets to disable Google Maps; Razor then uses its OpenStreetMap fallback without sending the key to Google. It also falls back automatically when Google Maps is unavailable or rejects the key.

## Run the application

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

In the second terminal, configure the Razor app to call the API and select seeded development records. Replace the example IDs with IDs returned by your local API if your seed data differs:

```powershell
$env:ApiSettings__BaseUrl = "http://localhost:5000"
$env:Development__CustomerId = "<seeded-customer-guid>"
$env:Development__ZoneId = "<seeded-zone-guid>"
dotnet run --project Frontend/MDMS.Web --launch-profile http
```

The Razor app listens at `http://localhost:5057`. Open that URL, then use the development role control in the sidebar to switch among End-user, Zone Admin, and Enterprise Admin views. It is a presentation aid, not authentication or authorization.

Configuration keys:

| Key | Used by | Purpose |
| --- | --- | --- |
| `ConnectionStrings:DefaultConnection` | API | PostgreSQL connection; provide locally through `ConnectionStrings__DefaultConnection`. |
| `Cors:AllowedOrigins` | API | Browser origins allowed by the API. The Razor server-side API clients do not require browser CORS. |
| `ApiSettings:BaseUrl` | Razor app | API base URL; override with `ApiSettings__BaseUrl`. |
| `Development:CustomerId` | Razor app | Seeded customer used for End-user and shared Profile pages. |
| `Development:ZoneId` | Razor app | Seeded zone used for Zone Admin pages. |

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

## Run the development stack with Docker Compose

From the repository root, copy the example if you have no local `.env` yet. Replace both password placeholders in `.env` with local values. For the PostgreSQL password, use a value without double quotes because Compose inserts it into a quoted connection-string field.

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

Stop the stack with `docker compose down`.

## Folder structure

```text
Backend/
  MDMS.Domain/          Entities and domain enums
  MDMS.Application/     Read services, DTOs, and query contracts
  MDMS.Infrastructure/  EF Core, PostgreSQL, migrations, and seed data
  MDMS.API/             HTTP controllers, Swagger, and API startup
Frontend/
  MDMS.Web/             ASP.NET Core MVC/Razor pages, API clients, and shared UI
  MDMS.React/           React SPA backed by the .NET API
Tests/MDMS.Tests/       Automated tests
```

The Razor request path is: **browser → MVC controller → typed API client → `ApiClientBase` → Backend endpoint → read service → EF Core/PostgreSQL**. Controllers map API DTOs into page/view models, and Razor views render shared tables, badges, charts, and feedback states.

## Phase 1 scope

Most Phase 1 pages are read-focused and support server-side search, filters, sorting, and pagination. Zone Admin meter and customer create/edit/status endpoints are available; other forms and settings remain read-only or placeholders. CSV import behavior is described below.

### Zone Admin CSV imports

For meters and customers, call the matching `/api/meters/import/validate` or `/api/customers/import/validate` endpoint to get per-row validation errors before importing. The matching `/import/csv` route imports valid rows, skips invalid rows, and returns the existing `importedCount` and `skippedCount` response. Validation errors remain available from the validation route. The accepted rows are saved together in one database transaction: if the batch transaction fails, none of those accepted rows are committed. The request and response shapes are unchanged. Imports use the Zone Admin's assigned zone from authenticated claims; clients do not select a zone in CSV data.

## Demo walkthrough

1. **Application shell:** show the shared header, theme toggle, responsive sidebar, active navigation, and development role switcher.
2. **End-user:** open Dashboard, Bills and Bill Details, Meter Data, and Alerts. Explain how the configured customer ID scopes API requests and how loading, empty, and error feedback works.
3. **Zone Admin:** open Dashboard, Meter Management and Meter Details, User Management and User Details, Reports, Generate Report, Alerts, and Settings. Explain that the development zone ID scopes data and that report generation/settings changes are placeholders in Phase 1.
4. **Enterprise Admin:** open Dashboard, Zone Management and Zone Details, Meter Management, User & Role Management, Reports, Alerts, Audit Logs, and Settings. Point out the all-zone filters, server-side table queries, year selector, and read-only configuration.
5. **Data path:** follow one page request from its Razor controller through its typed `ApiClientBase` service to the API controller, application read service, EF Core, and PostgreSQL.
6. **Code structure:** finish with the Domain, Application, Infrastructure, API, Razor frontend, and Tests projects in the solution.

## Safety and development-only pages

The `/dev/components` gallery and `/dev/force-error` route are guarded to Development. The development role selector is also disabled outside Development. Do not expose the development role switcher as production security; real authentication and role authorization are future work.
