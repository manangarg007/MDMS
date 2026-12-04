# AGENTS.md — MDMS repository context

## Current status (4 December 2026)

MDMS is in **Phase 2 (Behaviour and Access)**. Both frontends use `Backend/MDMS.API` and PostgreSQL. This snapshot reflects the working tree on `feature/b-08-i18n`, including React localisation. Check the target branch before assuming those changes are merged.

| Track | Current implementation |
|---|---|
| Backend (`Backend/`) | .NET 10 Web API, EF Core 10 and PostgreSQL. Provides JWT login, password reset, scoped reads and management writes, settings, notifications, and Zone Admin CSV operations. |
| React (`Frontend/MDMS.React/`) | React 19, TypeScript, Vite, Tailwind, React Router, Axios and Recharts. Runtime data access has moved to the .NET API. Legacy mock files and references still need cleanup. |
| Razor (`Frontend/MDMS.Web/`) | .NET 10 ASP.NET Core MVC with Razor Views, typed API clients and Chart.js. Reads from the shared API and still uses Phase 1 development-role access and several validation-only forms. |
| Tests (`Tests/MDMS.Tests/`) | xUnit architecture, controller guard and application use-case tests. |

The implementation status below comes from source inspection. Browser, PostgreSQL and SMTP workflows still need end-to-end verification. `README.md` and `status.md` contain Phase 1 descriptions. Verify routes against controllers and DTOs before relying on `docs/api-contract.md`.

## Backend

- `MDMS.Domain` owns entities, enums and domain rules. It has no project, EF Core or ASP.NET Core dependencies.
- `MDMS.Application` owns DTOs, pagination, interfaces and read/write use cases. Keep EF Core, ASP.NET Core, Infrastructure and frontend dependencies out of this layer.
- `MDMS.Infrastructure` implements PostgreSQL persistence, EF query execution, password hashing, JWT issuance and email. Development API startup applies migrations and runs the idempotent seeder. Migrations are in `Persistence/Migrations`, including `AddAuthAndMailEntities`.
- `MDMS.API` wires controllers, JWT Bearer validation, role policies, `ICurrentUser`, ProblemDetails with trace IDs, CORS and Development Swagger. Controllers and application services perform resource checks. The Development configuration sets `Security:RequireAuthForReads` to `false` for legacy clients, permitting anonymous access on reads that honor that switch. Base configuration sets it to `true`. Treat strict authenticated reads and active-account checks on every protected request as open Phase 2 verification and implementation work.

### Implemented API areas

| Area | Current API surface |
|---|---|
| Authentication | `/api/auth/login`, `forgot-password`, `reset-password`, `reset-password/{token}/validate`, `change-password`, `me`. App-managed PBKDF2 password hashes on `User`, hashed reset tokens and signed JWTs. ASP.NET Core Identity remains a brief requirement. |
| Management | Zone create/edit/status and deactivation impact, meter create/edit/status, customer create/edit/status, Enterprise user edit/status. See `ZonesController`, `MetersController`, `CustomersController` and `UsersController`. Management use cases write audit records. |
| Tables and dashboards | Paged reads across management lists, bills, readings, alerts, notifications and audit logs. Dashboard endpoints at `/api/dashboard/end-user`, `/api/dashboard/zone/{zoneId}` and `/api/dashboard/enterprise`. |
| CSV and bulk | `POST /api/{meters,customers}/import/validate` and `/import/csv`, plus existing JSON import routes. Zone Admin meter export at `GET /api/meters/export` and bulk deactivation at `POST /api/meters/bulk-deactivate`. |
| Settings and alerts | Zone and Enterprise settings, user profile and notification-preference writes, and admin alert status changes. See `SettingsController` and `AlertsController`. |
| Notifications | List and unread count, `PATCH /api/notifications/{id}/read` and `PATCH /api/notifications/read-all`. |
| Email | `Email:Mode` supports `Mailbox`, `Smtp` and `Both`. Development defaults to PostgreSQL-backed mailbox previews through `/api/mails`. The anonymous preview API is enabled in Development or when configured for `Mailbox`/`Both`. Current onboarding includes temporary-password emails. Time-limited account setup links and removing credentials or reset links from persisted mail previews remain open. |

JWT validation checks signature, issuer, audience and lifetime. Current tokens include extra user/scope claims and the configured fallback lifetime is 480 minutes. Align claims and lifetime with the brief, and verify scope and deactivation against trusted database records. Keep JWTs, passwords and reset tokens out of logs. Never place JWTs in URLs.

## React SPA

- `src/services/http.ts` exports one Axios instance, `backendHttp` (also the default export), using `VITE_BACKEND_API_BASE_URL` and defaulting to `http://localhost:5000`. It attaches the Bearer token and maps API errors. There is no global 401/403 response redirect interceptor. Route guards handle missing sessions and wrong roles.
- `src/features/auth/` implements API login, logout, forgot/reset password and browser-persisted sessions. `src/app/` holds role guards and route definitions. `SessionTimeout` implements a client-side inactivity logout with a settings lookup and a 30-minute fallback. JWT lifetime is configured separately.
- `src/services/api/`, feature services and `src/shared/hooks/useServerTable.ts` connect React screens to API paging, filters and sorting. Check each page before assuming all table state is reflected in the URL.
- End-user screens cover dashboard, bills and bill detail, meter data, alerts and profile. Zone screens cover dashboard, meters, customers, reports, alerts and settings. Enterprise screens cover dashboard, zones, meters, users, reports, alerts, audit logs and settings. Management screens wire API mutations, and Zone screens include CSV preview/import, meter export and bulk deactivation.
- The header bell uses the persisted notification API. Profile settings include password changes and notification preferences.
- Recharts renders dashboard and report data. Some analytics group API readings in the browser. Several CSV and print/PDF actions run in the browser, including bill printing and audit-log export. Dedicated shared report, audit-export, bill-PDF and zone-marker API routes are still open. The Enterprise Google Maps component uses API-backed data and requires `VITE_GOOGLE_MAPS_API_KEY`.
- English and Hindi i18next resources live in `src/i18n/locales/`. The header language switch persists selection in browser storage. Translation coverage and per-user persistence still need verification.
- `/dev/mailbox` and `src/services/mailService.ts` use `/api/mails`. They are separate from the retired mock infrastructure. Update them as part of the email-preview decision.

### Remaining mock cleanup

`db.json`, `scripts/generate-db.mjs`, root npm mock scripts/dependencies, `docs/json-server-cheatsheet.md` and stale React configuration/error text are still in the tree. The React runtime no longer needs `npm run server` or the zone-scope interceptor. Confirm any remaining references before deleting legacy assets, preserve the actual API base URL configuration, and verify seed coverage and behaviour against the Phase 2 demo requirements.

## Razor MVC

- `Program.cs` registers typed API clients under `Services/ApiClient/` with `ApiSettings:BaseUrl`. MVC controllers map API DTOs into view models. Use typed clients for writes and keep HTTP calls out of views.
- `Services/DevContext/`, `RoleMenuConfiguration` and Development-only `/dev/role` and `/dev/login-role/{role}` support the demo role UI. `Development:CustomerId` and `Development:ZoneId` drive seeded views. The account screens are present, but real API sign-in, authenticated server-side sessions, Bearer forwarding and proper 401/403 handling remain open.
- Read screens cover End-user, Zone Admin and Enterprise dashboards, tables and details. Several form actions still validate without saving, including profile/password/preferences and Zone meter creation. Inspect the corresponding MVC action before assuming a screen persists data.
- Complete the write flows, CSV/bulk operations, reports, live notifications and Enterprise map wiring against the same API contracts. Add field errors, saving states, confirmations and refresh behaviour as each flow lands.

## Phase 2 rules and open work

The React brief set a 3 December 2026 code deadline and a 4 December presentation. The Razor brief sets a 4–7 December work window and a 7 December presentation.

- No public registration or Enterprise Add Customer action. Enterprise Admin creates zones and assigns Zone Admins. Zone Admin creates customers within the assigned zone.
- Each meter has one owner and one zone, and the owner's zone must match. Enforce unique meter numbers and emails. End-users access their own records, Zone Admins their assigned zone and Enterprise Admins the organisation. Derive scope from authenticated identity and trusted records.
- Prefer soft deactivation. Exclude deactivated meters from active counts and block deactivated users from login and protected operations. Confirm destructive actions and show zone meter impact. Audit user, zone and meter creation, editing and status changes.
- Preserve existing GET routes, parameters and response shapes. Use optional filters, allow-listed sorts and server-side pagination with scope applied before reads, counts, writes or export. Keep writes transactional as appropriate and handle retry and concurrency. Add safe EF migrations that preserve existing data.
- CSV needs preview, row-level validation, confirmation, documented batch semantics and formula-injection protection. Reports should provide API-derived Day (24 hours), Week (7 days), Month (weeks 1–5) and Year (12 months) data. Report and bill PDFs should use stored data and include the relevant period, generated timestamp and scope.
- Keep tariff calculation, automatic billing, payments, continuous ingestion, simulators, automatic threshold alert generation, RabbitMQ, Worker Services, SignalR, outbox/DLX, advanced retries and deployment outside Phase 2.
- Verify all three role logins, 401/403 handling, cross-zone and cross-customer isolation, deactivation, onboarding/reset email, persisted writes, filtered CSV, notifications and report outputs. Reconcile README and API docs with the code when those flows land.

## Local development

PowerShell from the repository root. Start the API first.

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=localhost;Port=5432;Database=mdms_db;Username=postgres;Password=<local-password>"
dotnet run --project Backend/MDMS.API --launch-profile http
```

In a separate terminal, run the frontend you are working on.

```powershell
# React (http://localhost:5173)
Set-Location Frontend/MDMS.React
npm ci
npm run dev
```

```powershell
# Razor (http://localhost:5057), from repository root
$env:ApiSettings__BaseUrl = "http://localhost:5000"
dotnet run --project Frontend/MDMS.Web --launch-profile http
```

- The API HTTP profile uses `http://localhost:5000`. Allow the React origin (`http://localhost:5173`) in `Cors:AllowedOrigins`. Set `Email:AppBaseUrl` to the frontend that serves the reset path.
- Use local configuration for `Jwt:SecretKey`, `Jwt:Issuer`, `Jwt:Audience`, `Jwt:ExpiryMinutes` and `Email:*`. Development can generate an ephemeral signing key, so restarting with a generated key invalidates earlier tokens. Keep real credentials, signing keys, connection strings, map keys and customer exports out of version control.
- Development demo users include `enterprise.admin@mdms.in`, `zone.z01@mdms.in` and `u001@customers.mdms.in`. See the development-only `DemoPassword` in `MdmsSeedData.cs`.
- Run `dotnet test` from the root, especially after structural changes. Run `npm run build` and `npm run lint` in `Frontend/MDMS.React` for React changes.
- Generate schema changes with `dotnet ef migrations add <Name> --project Backend/MDMS.Infrastructure --startup-project Backend/MDMS.API --output-dir Persistence/Migrations`.

## Working agreements

Keep changes on focused feature branches and open a pull request per branch. Agree on API routes, DTOs and claims before splitting implementation. Update both frontends only when the task covers both tracks. Consult the actual controllers and client call sites before changing shared contracts. Refresh this file as Phase 2 work lands.
