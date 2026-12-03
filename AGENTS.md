# Agents.md — MDMS Repository Context

This file provides AI coding agents with a complete map of the **MDMS (Meter Data Management System)** repository, its **two frontends** (ASP.NET Core MVC/Razor Views and React + Vite), its **.NET 10 Clean Architecture backend**, and the **temporary `json-server` mock backend** currently wired to the React frontend.

---

## 1. High-Level Architecture

The repository (`MDMS.sln`) is in a **phased migration** from a `json-server` prototype to an ASP.NET Core + PostgreSQL backend:

| Layer | Path | Tech Stack | Status / Wiring |
|---|---|---|---|
| **Backend API** | `Backend/` | .NET 10, ASP.NET Core Web API, EF Core 10, PostgreSQL (`Npgsql`) | Phase 1 **read-only (`GET`)** REST API on `http://localhost:5000` |
| **Frontend 1 (Razor / MVC)** | `Frontend/MDMS.Web/` | .NET 10, ASP.NET Core MVC + Razor Views (`Controllers/`, `Views/`, `ViewComponents/`) | Wired directly to `Backend/MDMS.API` via typed `HttpClient`s (`ApiSettings:BaseUrl`) |
| **Frontend 2 (React SPA)** | `Frontend/MDMS.React/` | React 19, TypeScript, Vite 8, Tailwind CSS v4, React Router v7, Axios, Recharts | Currently wired to **temporary `json-server`** (`http://localhost:3000`); typed `.NET` API clients exist in `src/services/api/` for migration |
| **Temporary Mock Backend** | `db.json`, `scripts/generate-db.mjs` | `json-server` v1 beta, `@faker-js/faker` | Serves REST CRUD + auth/mail collections on `http://localhost:3000` for `MDMS.React` |
| **Tests** | `Tests/MDMS.Tests/` | .NET 10, xUnit | Architecture boundary tests + use-case unit tests (`dotnet test`) |
| **Docs** | `docs/` | Markdown | Migration/plan (`docs/Plan.md`), `json-server-cheatsheet.md`, and `docs/understanding/*` |

---

## 2. Backend (`Backend/`, .NET 10 Clean Architecture)

Dependency boundaries are strictly enforced by `Tests/MDMS.Tests/Architecture/ArchitectureBoundaryTests.cs`:

- **`Backend/MDMS.Domain/`**
  - Pure domain entities (`Alert`, `AuditLog`, `Bill`, `BillDay`, `EnterpriseSettings`, `Meter`, `MeterReading`, `Notification`, `User`, `UserNotificationPreference`, `Zone`, `ZoneSettings`), `BaseEntity`, `DomainException`, and enums (`AlertSeverity`, `AlertStatus`, `AuditLogStatus`, `BillStatus`, `MeterStatus`, `NotificationType`, `TariffCategory`, `UserRole`, `UserStatus`, `ZoneStatus`).
  - **Rule**: Must NOT reference `MDMS.*`, `EntityFrameworkCore`, or `AspNetCore`.

- **`Backend/MDMS.Application/`**
  - DTOs (`DTOs/*Dtos.cs`), pagination helpers (`Common/Models/PaginationBounds.cs`, `PaginationModels.cs`), interfaces (`Common/Interfaces/IApplicationDbContext.cs`, `IAsyncQueryableExecutor.cs`, `I*ReadService.cs`), and read-only use-case services (`UseCases/*/*ReadService.cs`).
  - **Rule**: Must NOT reference `MDMS.Infrastructure`, `MDMS.API`, `MDMS.Web`, `EntityFrameworkCore`, or `AspNetCore`.

- **`Backend/MDMS.Infrastructure/`**
  - EF Core 10 + PostgreSQL (`Npgsql.EntityFrameworkCore.PostgreSQL`), `ApplicationDbContext`, entity configurations (`Persistence/Configurations/`), migrations (`Persistence/Migrations/`), `EfAsyncQueryableExecutor`, and dev seeders (`Persistence/Seed/DatabaseInitializer.cs`, `MdmsSeedData.cs`).
  - Requires `ConnectionStrings:DefaultConnection` (see `Backend/MDMS.API/appsettings.Development.json.example`).
  - **Rule**: Must NOT reference `MDMS.API` or `MDMS.Web`.

- **`Backend/MDMS.API/`**
  - ASP.NET Core Web API (`Program.cs`):
    - Registers `AddApplication()`, `AddInfrastructure()`, `ProblemDetails` (with `traceId`), `ExceptionHandlingMiddleware`, `JsonStringEnumConverter`, Swagger/OpenAPI (Development), and CORS policy `"FrontendPolicy"` (`Cors:AllowedOrigins`).
    - In Development, `InitializeDatabaseAsync()` runs migrations/seeding on startup.
    - **Important**: Currently **Phase 1 read-only** — all controllers (`AlertsController`, `AuditLogsController`, `BillsController`, `CustomersController`, `DashboardController`, `HealthController`, `MetersController`, `NotificationsController`, `SettingsController`, `UsersController`, `ZonesController`) only expose `[HttpGet]` endpoints under `/api/...`.
    - Launch profiles (`Properties/launchSettings.json`): `http` -> `http://localhost:5000`; `https` -> `https://localhost:7043;http://localhost:5208`.

---

## 3. Frontend 1 — Razor Views / ASP.NET Core MVC (`Frontend/MDMS.Web/`)

> **Note**: Although often referred to as "Razor Pages", `MDMS.Web` is structured as **ASP.NET Core MVC with Razor Views** (`Controllers/`, `Views/`, `ViewModels/`, `ViewComponents/`), not `.cshtml.cs` PageModels.

- **Backend Wiring (`Program.cs`)**:
  - Requires `ApiSettings:BaseUrl` (validated on startup; throws if missing/invalid). Set via `ApiSettings__BaseUrl` env var or `appsettings.Development.json`.
  - Registers typed `HttpClient` services in `Services/ApiClient/`: `IMdmsApiClient`, `IDashboardApiClient`, `IBillsApiClient`, `IMeterDataApiClient`, `INotificationsApiClient`, `IUserProfileApiClient`, `IZonesApiClient`, `ICustomersApiClient`, `IMetersApiClient`.
- **Roles & Development Auth**:
  - `Configuration/RoleMenuConfiguration.cs` defines 3 roles (`EndUser`, `ZoneAdmin`, `EnterpriseAdmin`) and their sidebar menus (`SidebarMenuViewComponent`).
  - In Development, `Services/DevContext/DevContext.cs` and `Controllers/DevelopmentRoleController.cs` (`/dev/role`, `/dev/login-role/{role}`) store the active role in a cookie so developers can switch roles without full auth.
- **Routes**:
  - `/user/*` (`UserController`), `/zone/*` (`ZoneController`), `/enterprise/*` (`EnterpriseController`), `/account/*` (`AccountController`), `/profile/*` (`ProfileController`), `/utility/*` (`UtilityController`), `/dev/*` (`DevComponentsController`, `DevelopmentRoleController`).
- **Ports**: `http://localhost:5057` (`http` profile) or `https://localhost:7261;http://localhost:5057` (`https` profile).

---

## 4. Frontend 2 — React SPA (`Frontend/MDMS.React/`) & Temporary `json-server`

### Important Directory / `package.json` Gotcha
There are **two** `package.json` files in the repo:
1. **Root `package.json`**: Used to run the **temporary `json-server`** (`npm run server` -> `json-server db.json --port 3000`) and **seed `db.json`** (`npm run seed` -> `node scripts/generate-db.mjs`). The Vite/React source files do **not** live at the root.
2. **`Frontend/MDMS.React/package.json`**: Used to run, build, and lint the **React application** (`npm run dev` on `http://localhost:5173`, `npm run build`, `npm run lint`, `npm run preview`).

### Dual HTTP Client Wiring (`Frontend/MDMS.React/src/services/http.ts`)
`http.ts` exports **two** Axios instances:
1. **`http` (default export)** -> `VITE_API_BASE_URL` (default `http://localhost:3000`, `json-server` backed by `db.json`), with the `applyZoneApiScope` request interceptor (`src/services/zoneApiScope.ts`).
   - **All active feature services** (`src/features/auth/*`, `src/features/end-user/*`, `src/features/zone/*`, `src/features/enterprise/*`, `src/services/auditService.ts`, `src/services/mailService.ts`, etc.) currently talk to `json-server` via `http`.
2. **`backendHttp`** (used by `getJson` / `getJsonOrNull`) -> `VITE_BACKEND_API_BASE_URL` (default `http://localhost:5000`, `MDMS.API`), without the `json-server` interceptor.
   - Typed `.NET` API clients exist in `src/services/api/` (`contracts.ts`, `healthApi.ts`, `zonesApi.ts`, `customersApi.ts`, `metersApi.ts`), ready for incremental migration of React features from `json-server` to `MDMS.API`.

### Temporary `json-server` (`db.json` & `scripts/generate-db.mjs`)
- Deterministic seed (`faker.seed(20261125)`). Demo password for generated users: `MdmsDemo123!` (hashed with PBKDF2-SHA256).
- Top-level collections in `db.json`: `zones`, `users`, `meters`, `meterIdCounter`, `bills`, `billDays`, `readings`, `consumptionSeries`, `alerts`, `notifications`, `auditLogs`, `settings`, `passwordResetTokens`, `mails`.
- Includes a local `/dev/mailbox` flow (`DevMailboxPage.tsx`, `mailService.ts`) that writes credential & password-reset emails to `db.json` `/mails`.

### React Feature Organization (`Frontend/MDMS.React/src/`)
- `app/`: Router (`routes.tsx`), `ProtectedRoute.tsx`, `AuthRedirects.tsx`, `lazyPages.ts`.
- `features/auth/`: Login, forgot/reset password, dev mailbox (`AuthProvider.tsx`, `authService.ts`).
- `features/end-user/`: `/user/dashboard`, `/user/bills`, `/user/bills/:billId`, `/user/meter-data`, `/user/alerts`.
- `features/zone/`: `/zone/dashboard`, `/zone/meters`, `/zone/meters/:meterId`, `/zone/users`, `/zone/reports`, `/zone/alerts`, `/zone/settings`.
- `features/enterprise/`: `/enterprise/dashboard`, `/enterprise/zones`, `/enterprise/zones/:zoneId`, `/enterprise/meters`, `/enterprise/users`, `/enterprise/reports`, `/enterprise/alerts`, `/enterprise/audit-logs`, `/enterprise/settings`.
- `shared/`: Layout (`AppLayout`, `Sidebar`, `Header`, `SessionTimeout`), UI components, theme, toast, table/form hooks, types, and validators.

---

## 5. Common Commands

### .NET Backend + Razor/MVC Frontend + Tests (PowerShell, from repo root)
```powershell
# Run architecture & unit tests
dotnet test

# Terminal 1: Start .NET Backend API (http://localhost:5000)
dotnet run --project Backend/MDMS.API --launch-profile http

# Terminal 2: Start Razor/MVC Frontend (http://localhost:5057)
$env:ApiSettings__BaseUrl = "http://localhost:5000"
dotnet run --project Frontend/MDMS.Web
```

### React Frontend + Temporary `json-server`
```powershell
# Terminal 1 (from repo root): Seed & start json-server (http://localhost:3000)
npm run seed
npm run server

# Terminal 2 (from Frontend/MDMS.React): Start React Vite dev server (http://localhost:5173)
cd Frontend/MDMS.React
npm run dev
```

---

## 6. Key Guidelines for Agents Working in This Repo

1. **Check which backend a frontend talks to before making changes**:
   - `MDMS.Web` talks to `Backend/MDMS.API` (`http://localhost:5000`).
   - `MDMS.React` feature pages currently talk to `json-server` (`http://localhost:3000`), while `src/services/api/*` targets `MDMS.API` (`http://localhost:5000`). Do not mix up `http` (`json-server`) and `backendHttp` (`MDMS.API`) unless intentionally migrating a feature.
2. **Respect `MDMS.API` Phase 1 read-only scope**: All existing controllers in `Backend/MDMS.API/Controllers/` are `GET`-only. Adding mutations requires new application use-cases/commands and controller endpoints.
3. **Respect Clean Architecture boundaries**: Run `dotnet test` after any `.NET` project reference or structural change to ensure `ArchitectureBoundaryTests` passes.
4. **Update both frontends only when asked**: Because `MDMS.Web` and `MDMS.React` are parallel frontends, clarify or check scope before duplicating UI changes across both.
5. **Consult `docs/`**: Check `docs/Plan.md`, `docs/json-server-cheatsheet.md`, and `docs/understanding/00-index.md` for deeper design context.
