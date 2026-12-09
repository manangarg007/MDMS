# AGENTS.md — MDMS repository context

## Current status (9 December 2026)

MDMS has moved into **Phase 3 (Billing, Payments, Threshold Alerts & Bulk Meter Commands)** on top of Phase 2. Both frontends use `Backend/MDMS.API` and PostgreSQL. Check the target branch and recent commits before assuming additional work has landed.

| Track | Current implementation |
|---|---|
| Backend (`Backend/`) | .NET 10 Web API, EF Core 10, PostgreSQL and RabbitMQ (`RabbitMQ.Client`). Provides JWT login, account setup links, password reset, strict authenticated/scoped reads, active-account validation, management writes, settings, user preferences, notifications, reports, map markers, Zone Admin CSV/bulk operations, tariff/billing management, Razorpay test-mode payments, high-consumption threshold alerts, and bulk meter command publishing/processing through `MDMS.Worker`. |
| React (`Frontend/MDMS.React/`) | React 19, TypeScript, Vite, Tailwind, React Router, Axios and Recharts. Runtime data access uses the .NET API; no local mock backend or `json-server` remnants remain. |
| Razor (`Frontend/MDMS.Web/`) | .NET 10 ASP.NET Core MVC with Razor Views, typed API clients and Chart.js. Uses cookie + server-side ticket JWT auth, revamped split `/login` & `/forgot-password` showcase layout, persisted management/profile/settings/billing/payment writes, Razorpay Standard Checkout in test mode, payment history and receipts, bulk meter commands UI, threshold alerts UI, CSV/bulk operations, notification inbox, `en`/`hi` localization, idle logout and Google Maps with Leaflet fallback. |
| Worker (`Backend/MDMS.Worker/`) | .NET 10 hosted service consumes RabbitMQ meter commands, simulates ping/latest-reading operations, retries processing up to the configured attempt limit, persists command results/readings, and invokes high-consumption alert evaluation. |
| Local deployment | `docker-compose.yml` runs the API, Razor MVC app, PostgreSQL, RabbitMQ and meter-command worker. This is a local development stack, not a production deployment configuration. |
| Tests (`Tests/MDMS.Tests/`) | xUnit tests covering architecture boundaries, controller guards, JWT/active-account validation, concurrency conflict middleware, RabbitMQ options/publisher, bulk command scoping and processing, alerts, billing, Razorpay payments, and application use cases. |

The implementation status below comes from source inspection of `main` at `af4e7f8` (9 December 2026). Browser, PostgreSQL, SMTP, Razorpay test-checkout and Docker Compose workflows still need end-to-end verification. `status.md` remains a Phase 1-era report; `README.md` has newer local-stack and payment notes but may still lag implementation. Verify routes against controllers and DTOs before relying on `docs/api-contract.md`.

## Backend

- `MDMS.Domain` owns entities, enums and domain rules. It has no project, EF Core or ASP.NET Core dependencies.
- `MDMS.Application` owns DTOs, pagination, interfaces and read/write use cases. Keep EF Core, ASP.NET Core, Infrastructure and frontend dependencies out of this layer.
- `MDMS.Infrastructure` implements PostgreSQL persistence, EF query execution, ASP.NET Core Identity password hashing/tokens, JWT issuance, email, the Razorpay HTTP gateway (test keys only), and RabbitMQ publishing (`RabbitMqMeterCommandPublisher`). Development API startup applies migrations and runs the idempotent seeder. Migrations are in `Persistence/Migrations`, including `AddUserPreferences`, `IntegrateAspNetCoreIdentity`, `RedactSensitiveMailPreviews`, `AddAdminConcurrencyTokens`, `AddRefreshTokenSessions`, `AddPhase3BillingAndTariff`, `AddBulkMeterCommands`, `AddPhase3MockPayments`, `AddHighConsumptionAlerts`, `AddPaymentIdempotencyKey`, `AddRecurringPaymentLateFees`, `AddRazorpayPaymentOrders`, `BackfillBillTariffRates`, `AddBillTariffBreakdown`, and `RetireLegacyBillTariff`.
- `MDMS.API` wires controllers, JWT Bearer validation, role policies (`EnterpriseOnly`, `ZoneOrEnterprise`, `EndUserOnly`), `ICurrentUser`, ProblemDetails with trace IDs (including `409` concurrency handling), CORS and Development Swagger. `ApiControllerBase` enforces `[Authorize]` and `EnsureReadAuthorized()` strictly requires `IsAuthenticated` (`Security:RequireAuthForReads` has been removed). `AccountJwtAuthentication` validates token issuer, audience, lifetime, active user status (`401` if missing/inactive) and DB role/zone scope (`403` on stale scope), with `UseRejectedBearerHandling()` returning `ProblemDetails`.

### Implemented API areas

| Area | Current API surface |
|---|---|
| Authentication | `/api/auth/login`, `refresh`, `logout`, `forgot-password`, `setup-password`, `reset-password`, `reset-password/{token}/validate`, `change-password`, `me`. 10-minute signed access JWTs and hashed, single-use rotating refresh sessions stored in PostgreSQL. React refreshes through an HttpOnly cookie; Razor stores the refresh token in its protected server-side auth ticket (`DistributedCacheTicketStore`). Password setup/reset/change and logout revoke refresh sessions. |
| Management | Zone create/edit/status and deactivation impact, meter create/edit/status, customer create/edit/status, Enterprise user edit/status. See `ZonesController`, `MetersController`, `CustomersController` and `UsersController`. Management use cases write audit records and use concurrency tokens. |
| Tables, dashboards & reports | Paged reads across management lists, bills, readings, alerts, notifications and audit logs. Dashboard endpoints at `/api/dashboard/end-user`, `/api/dashboard/zone/{zoneId}` and `/api/dashboard/enterprise`. Reporting and map endpoints at `/api/reports/consumption`, `/api/reports/audit-logs`, `/api/bills/{id}/pdf` and `/api/zones/markers`. |
| CSV and bulk | `POST /api/{meters,customers}/import/validate` and `/import/csv`, plus existing JSON import routes. Zone Admin meter export at `GET /api/meters/export` and bulk deactivation at `POST /api/meters/bulk-deactivate`. |
| Settings and alerts | Zone and Enterprise settings (`GET /api/settings/enterprise` restricted to `EnterpriseOnly`), per-user language/theme preferences (`GET/PATCH /api/settings/me/preferences`), user profile and notification-preference writes, admin alert status changes, and high-consumption threshold alert evaluation (`AlertRuleEvaluator`). See `SettingsController` and `AlertsController`. |
| Billing & Payments | Tariff configuration and bill generation/management (`BillsController`, `IBillService`), including persisted tariff breakdowns and recurring late fees. End-user Razorpay Standard Checkout is restricted to test credentials; order creation uses idempotency keys, payment verification validates the provider signature and confirmed payment details, and users can list transactions and download successful-payment receipts. See `PaymentsController`, `IPaymentService`, and `RazorpayGateway`. |
| Bulk Meter Commands | `POST /api/meter-commands/bulk`, `GET /api/meter-commands/{requestId}`, and `GET /api/meter-commands/{requestId}/commands` (`MeterCommandsController`). Persists `BulkCommandRequest` and `MeterCommand` rows in PostgreSQL first, publishes per-command messages to RabbitMQ (`IMeterCommandPublisher`) and transitions to `Queued`, leaving rows safely `Pending` on broker failure. |
| Meter Command Worker | `MDMS.Worker` consumes RabbitMQ commands with manual acknowledgements, validates messages against persisted command/request/meter data, and updates command/request status. `MeterCommandSimulator` provides simulated ping and latest-reading responses, bounded configured attempts, persisted readings, and alert evaluation; this is not live meter telemetry or physical command execution. |
| Payments | End-user-only `POST /api/bills/{billId}/payments/razorpay/order`, `POST /api/payments/razorpay/verify` and `/failure`; `GET /api/bills/{billId}/payments`, `GET /api/payments`, and `GET /api/payments/{transactionId}/receipt`. Order creation is idempotent; payment verification checks Razorpay signature and confirmed provider details, and receipts are available only for successful payments. |
| Notifications | List and unread count, `PATCH /api/notifications/{id}/read` and `PATCH /api/notifications/read-all`. |
| Email | `Email:Mode` supports `Mailbox`, `Smtp` and `Both` (Development defaults to `Mailbox`). Onboarding sends time-limited (24-hour), single-use account setup links (`${baseUrl}/setup-password#{setupToken}`) via `AccountSetupService` rather than temporary passwords; `X-MDMS-Frontend: Razor` selects `Email:RazorAppBaseUrl` over `Email:AppBaseUrl`. `/api/mails` is enabled only in `Development`, and persisted mail previews redact sensitive credentials and setup/reset links. |

JWT validation checks signature, issuer, audience and lifetime (30s clock skew). `HttpContextCurrentUser` reads `UserId`, `Role` and `ZoneId` (`UserName` returns empty; names/emails are not embedded in JWTs). Refresh tokens are opaque, stored only as hashes, rotated after use, and family-revoked when reuse is detected. Keep JWTs, passwords and refresh/reset/setup tokens out of logs. Never place JWTs in URLs.

## React SPA

- `src/services/http.ts` exports one Axios instance, `backendHttp` (also the default export), using `VITE_BACKEND_API_BASE_URL` and defaulting to `http://localhost:5000` with `withCredentials: true` and `X-MDMS-Frontend: React`. It attaches the Bearer token, proactively refreshes expired tokens via `/api/auth/refresh` (coordinated with `navigator.locks` when available), retries once on `401`, displays a toast on `409` concurrency conflicts, and clears the session on `401`/`403`. Role-forbidden routes sign the user out.
- `src/features/auth/` implements API login, logout, forgot/reset password, account setup (`/setup-password` reading token from `location.hash`) and browser-persisted sessions. `src/app/` holds role guards (`ProtectedRoute.tsx`) and route definitions. `SessionTimeout.tsx` implements a client-side inactivity logout with a 30-minute fallback and fetches `autoLogoutMinutes` from `getEnterpriseSettings()` for the `enterprise` role.
- `src/services/api/`, feature services and `src/shared/hooks/useServerTable.ts` connect React screens to API paging, filters and sorting; `useServerTable` syncs `page`, `pageSize`, `sort`, `order`, `search` and `filter.*` with `window.location.search`.
- End-user screens cover dashboard, bills and bill detail, meter data, alerts and profile. Zone screens cover dashboard, meters, meter details, customers, reports, alerts and settings. Enterprise screens cover dashboard, zones, zone details, meters, users, reports, alerts, audit logs and settings. Management screens wire API mutations, and Zone screens include CSV preview/import, meter export and bulk deactivation.
- The header bell polls `/api/notifications` and `/api/notifications/unread-count` every 30s. Profile settings include profile updates, password changes, notification preferences and theme toggle.
- Recharts renders dashboard and report data. Reports, audit exports, bill PDFs and Enterprise map markers use dedicated API routes. `EnterpriseZoneMap.tsx` loads `/api/zones/markers` and uses `VITE_GOOGLE_MAPS_API_KEY` when set, automatically falling back to Leaflet + OpenStreetMap tiles if the key is missing/rejected or fails to load.
- English (`en`) and Hindi (`hi`) i18next resources live in `src/i18n/locales/`. `UserPreferencesProvider.tsx` caches language and theme in `localStorage` and syncs them with `GET/PATCH /api/settings/me/preferences` when authenticated.
- Keep `/dev/mailbox` and `src/services/mailService.ts` API-backed through `/api/mails`; they belong to the email-preview workflow.

### React runtime

The React app is maintained in `Frontend/MDMS.React` and uses `Backend/MDMS.API` for data. Run `npm ci`, `npm run dev`, `npm run build` and `npm run lint` from that directory. Keep the API base URL in `VITE_BACKEND_API_BASE_URL`; do not add a browser-side mock database or mock server scripts. The development mailbox is API-backed and belongs to the email-preview workflow.

## Razor MVC

- `Program.cs` registers `IAuthApiClient` (with `X-MDMS-Frontend: Razor`) and typed API clients under `Services/ApiClient/` sharing the `"MDMS.API"` `HttpClient` with `BearerTokenHandler` and `ApiSettings:BaseUrl`, including `IMeterCommandsApiClient`. MVC controllers map API DTOs into view models; keep HTTP calls out of views.
- `Services/DevContext/`, `/dev/role` and `/dev/login-role/{role}` have been removed (only `/dev/components` and Development-only `/dev/force-error` remain). Controllers read identity and zone scope from authenticated claims (`ClaimTypes.NameIdentifier` and `"zoneId"`).
- Cookie auth (`mdms.web.auth`, `HttpOnly`, `SameSite=Lax`, 60-minute expiration) is backed by `DistributedCacheTicketStore`. `BearerTokenHandler` attaches the access token, signs out on `403`, and rotates refresh tokens on `401` with per-token-hash `SemaphoreSlim` locking and a 20s rotation cache before replaying requests. `AccountController` implements `/login`, `/logout`, `/forgot-password`, `/check-email`, `/setup-password`, `/reset-password/{token}` and `/password-updated`. `/login` and `/forgot-password` use a two-column split layout with the reusable `_AuthShowcasePanel.cshtml` (`wwwroot/css/auth-showcase.css`, `wwwroot/js/auth-showcase.js`).
- All End-user, Zone Admin, Enterprise Admin, Billing, Razorpay test-checkout/payment history, Bulk Commands, Alerts, and Profile/Settings screens are wired to the API with persisted writes, confirmations, concurrency tokens and CSV/PDF downloads.
- `NotificationBellViewComponent` and `NotificationActionsController` provide the header notification inbox (`POST /notifications/{id}/read`, `POST /notifications/read-all`). `IdleTimeoutViewComponent` and `wwwroot/js/idle-logout.js` handle cross-tab inactivity logout using `EnterpriseSettings.AutoLogoutMinutes` for `EnterpriseAdmin` and a 30-minute fallback otherwise.
- `en`/`hi` localization uses `Resources/SharedResource*.resx`, `SavedPreferenceRequestCultureProvider` (backed by `IUserPreferencesApiClient`) and the header language selector (`POST /profile/language`). `Views/Enterprise/Dashboard.cshtml` renders `/api/zones/markers` via Google Maps (`GoogleMaps:ApiKey` and `GoogleMaps:Enabled`) with automatic fallback to Leaflet + OpenStreetMap.

## Phase 2 & Phase 3 rules and open work

- No public registration or Enterprise Add Customer action. Enterprise Admin creates zones and assigns Zone Admins. Zone Admin creates customers within the assigned zone.
- Each meter has one owner and one zone, and the owner's zone must match. Enforce unique meter numbers and emails. End-users access their own records, Zone Admins their assigned zone and Enterprise Admins the organisation. Derive scope from authenticated identity and trusted records.
- Prefer soft deactivation. Exclude deactivated meters from active counts and block deactivated users from login and protected operations. Confirm destructive actions and show zone meter impact. Audit user, zone and meter creation, editing and status changes.
- Preserve existing GET routes, parameters and response shapes. Use optional filters, allow-listed sorts and server-side pagination with scope applied before reads, counts, writes or export. Keep writes transactional as appropriate and handle retry and concurrency. Add safe EF migrations that preserve existing data.
- CSV needs preview, row-level validation, confirmation, documented batch semantics and formula-injection protection. Reports should provide API-derived Day (24 hours), Week (7 days), Month (weeks 1–5) and Year (12 months) data. Report and bill PDFs should use stored data and include the relevant period, generated timestamp and scope.
- Phase 3 includes tariff/billing management, Razorpay test-mode End-user bill payments, recurring late fees, high-consumption threshold alerts, RabbitMQ bulk command publishing, and a Worker that simulates ping/latest-reading command results. Docker Compose provides a local five-service stack. Still open: live meter ingestion and hardware adapters, SignalR, outbox/DLX, advanced retry/dead-letter handling, and production deployment configuration.
- Remaining verification/doc work: end-to-end verification across all three role logins, 401/403 handling, cross-zone and cross-customer isolation, deactivation, onboarding/reset email (including SMTP), Razorpay test checkout, persisted writes, filtered CSV, notifications, report outputs, and RabbitMQ worker processing against live PostgreSQL, plus reconciling `status.md` and `docs/api-contract.md` with the implemented code.

## Local development

PowerShell from the repository root. Start the API first.

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=localhost;Port=5432;Database=mdms_db;Username=postgres;Password=<local-password>"
dotnet run --project Backend/MDMS.API --launch-profile http
```

For the local container stack, copy `.env.example` to `.env`, replace its local database and RabbitMQ password placeholders, then run:

```powershell
Copy-Item .env.example .env
# Edit .env before startup.
docker compose up --build -d
docker compose ps
docker compose logs api worker
```

Compose starts the API, Razor Web, PostgreSQL, RabbitMQ, and meter-command Worker. It is for local development; production deployment is not configured here.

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

- The API HTTP profile uses `http://localhost:5000`. Allow the frontend origins (`http://localhost:5173`, `http://localhost:5057`) in `Cors:AllowedOrigins`. Set `Email:AppBaseUrl` (React) and `Email:RazorAppBaseUrl` (Razor) to the frontends serving `/setup-password` and `/reset-password`.
- Use local configuration for `Jwt:SecretKey`, `Jwt:Issuer`, `Jwt:Audience`, `Jwt:ExpiryMinutes`, `Email:*` (see `README.md` for Gmail SMTP env vars), `RabbitMQ:*` (`HostName`, `Port`, `UserName`, `Password`, `Exchange`, `Queue`, `RoutingKey`, `Enabled`), `MeterCommandExecution:*`, `Razorpay:KeyId` / `Razorpay:KeySecret` (test keys only), and `GoogleMaps:ApiKey` / `VITE_GOOGLE_MAPS_API_KEY`. .NET environment variables use `__` for nested settings (for example `Razorpay__KeyId`). Development can generate an ephemeral JWT signing key, so restarting with a generated key invalidates earlier tokens. Keep real credentials, signing keys, connection strings, map keys and customer exports out of version control.
- Development demo users include `enterprise.admin@mdms.in`, `zone.z01@mdms.in` and `u001@customers.mdms.in`. See the development-only `DemoPassword` in `MdmsSeedData.cs`.
- Run `dotnet test` from the root, especially after structural changes. Run `npm run build` and `npm run lint` in `Frontend/MDMS.React` for React changes.
- Generate schema changes with `dotnet ef migrations add <Name> --project Backend/MDMS.Infrastructure --startup-project Backend/MDMS.API --output-dir Persistence/Migrations`.

## Working agreements

Keep changes on focused feature branches and open a pull request per branch. Agree on API routes, DTOs and claims before splitting implementation. Update both frontends only when the task covers both tracks. Consult the actual controllers and client call sites before changing shared contracts. Refresh this file as Phase 3 work lands.
