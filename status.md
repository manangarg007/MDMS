# MDMS Codebase Status Report

*Generated from codebase scan on 2026-12-04*

## Overview

MDMS (Meter Data Management System) is a Phase 1 read-only meter data application with an ASP.NET Core MVC/Razor UI (`Frontend/MDMS.Web`) and a typed REST API (`Backend/MDMS.API`). The API reads PostgreSQL data through EF Core.

## Architecture

### Backend (.NET 8)

**Structure:**

- `MDMS.Domain` - Entities, enums, and domain logic
  - 15 entity classes: `Meter`, `User`, `Zone`, `Alert`, `AuditLog`, `Bill`, `BillDay`, `Notification`, `Settings`, etc.
  - 11 enum files: `MeterStatus`, `UserStatus`, `ZoneStatus`, `AlertSeverity`, `AlertStatus`, `AuditLogStatus`, `NotificationType`, `TariffCategory`, `UserRole`, `UserStatus`
  - Common base class: `BaseEntity` (provides `Id` and `CreatedAtUtc`)

- `MDMS.Application` - Read services, DTOs, and query contracts
  - 11 use case folders: `Alerts`, `AuditLogs`, `Auth`, `Bills`, `Customers`, `Dashboards`, `Meters`, `Notifications`, `Settings`, `Zones`
  - DTOs in `DTOs/` folder covering all entities and query parameters
  - Record types: `MeterDto`, `MeterReadingDto`, `MeterDetailsDto`, `MeterQueryParams`, `BillDto`, etc.
  - Paged result type: `PagedResult<T>` (items, totalCount, page, pageSize, totalPages)
  - Key use case services:
    - `MeterService.cs` - Full meter CRUD and query operations (19,507 bytes)
    - `MeterReadService.cs` - Meter reading operations
    - `BillReadService.cs` - Bill reading operations
    - `DashboardReadService.cs` - Dashboard data retrieval (14,946 bytes)

- `MDMS.Infrastructure` - EF Core, PostgreSQL, migrations, seed data
  - `ApplicationDbContext` - DbContext with 23 DbSets for all entities
    - DbSets: Users, Zones, Meters, MeterReadings, Bills, BillDays, Alerts, Notifications, AuditLogs, ZoneSettings, EnterpriseSettings, UserNotificationPreferences, PasswordResetTokens, MailMessages
  - `IApplicationDbContext` interface with AsNoTracking query providers
  - Transaction support: `ExecuteInTransactionAsync`
  - Model configurations via `ApplyConfigurationsFromAssembly`
  - Seed data in `Persistence/Seed/` - Idempotent seeder for Phase 1 data
    - `MdmsSeedData.cs` (766 lines) - Core seeding logic
    - `DatabaseInitializer.cs` - Orchestrates migration + seeding

- `MDMS.API` - HTTP controllers, Swagger, API startup
  - 14 controllers: `Alerts`, `ApiControllerBase`, `AuditLogs`, `Auth`, `Bills`, `Customers`, `Dashboard`, `Health`, `Mails`, `Meters`, `Notifications`, `Settings`, `Users`, `Zones`
  - Middleware pipeline in `Middleware/`
  - Program.cs with API configuration

### API Endpoints (key)

- `GET /api/meters` - with zone/owner filter, search, status, tariff, sort pagination
- `GET /api/meters/{id}` - meter details
- `GET /api/meters/{id}/readings` - meter readings paged
- `GET /api/zones` - zones paged (Enterprise only)
- `GET /api/customers` - customers paged (ZoneAdmin scoped)
- `GET /api/dashboard/end-user` - end user dashboard data
- `GET /api/dashboard/zone/{zoneId}` - zone dashboard data
- `GET /api/dashboard/enterprise` - enterprise dashboard data
- `POST /api/auth/login` - authentication
- `PATCH /api/alerts/{id}/status` - alert status update
- Various settings and profile endpoints

### Data Model Rules (Domain)

- **One owner, one zone per meter**: Each meter belongs to exactly one owner and one zone
- **Zone consistency**: Owner's zone must match meter's zone
- **No meter in two zones**: Enforced at business logic level
- **Unique meterNumber** (case-insensitive)
- **Role-based scoping**: EndUser scoped to own ownerId, ZoneAdmin to own zoneId, EnterpriseAdmin across all zones

### Seed Data (Phase 1)

- **5 zones**: Koramangala (Z01), Indiranagar (Z02), Whitefield (Z03), Jayanagar (Z04), Electronic City (Z05) - Bengaluru area
- **65 users**: 
  - 2 Enterprise Admins (E01, E02)
  - 5 Zone Admins (ZA01-ZA05), each administering one zone
  - 60 EndUser customers (12 per zone), with 59 Active and 1 Deactivated
- **Meters**: 
  - 5 zones × (12 customers × 1 primary meter + 3 multi-meter) = ~75 meters
  - Mix of Active, Deactivated, and Maintenance status
  - Tariff categories: Residential, Commercial, Industrial
- **MeterReadings**: 
  - 365-day + 24-hour hourly series for 10 selected meters (2 per zone)
  - 30-day series for remaining meters
  - Source: "SmartMeter" with calibration notes
- **Bills**: 
  - 60 customers × 12 months = 720 bills
  - Bill status cycle: Pending (latest), Overdue (1 month ago), Paid (10 months)
  - 720 BillDay rows with daily units/cost breakdown
  - Tariff rates: Industrial 9.25, Commercial 7.80, Residential 5.60 (INR/kWh)
- **Alerts**: 25 alerts across zones/meters
  - Templates: Meter Tamper, High Load, Under-Voltage, Abnormal Reading, Inactive Meter
  - Severities: Critical, Warning, Info
  - Statuses: Pending, Acknowledged, Resolved
- **Notifications**: 25 notifications
  - Types: BillGenerated, PaymentDue, PaymentReceived, HighConsumption, Maintenance
  - First 8 go to customers[0] (U001), rest distributed
- **AuditLogs**: 36 entries
  - Actions: UpdateZoneSettings, CreateMeter, UpdateMeterStatus, AcknowledgeAlert, ResolveAlert, GenerateZoneReport, UpdateEnterpriseSettings, AssignZoneAdmin
  - Statuses: Success (most), Failed (1 per 11)
- **EnterpriseSettings**: DataRetentionDays=365, AutoLogoutMinutes=30, AuditLogRetentionDays=730, Timezone=Asia/Kolkata, DefaultLanguage=en-IN, Currency=INR
- **ZoneSettings** per zone: High/Low consumption thresholds, voltage limits, tamper alerts, inactive meter duration
- **UserNotificationPreferences** per user: Email/SMS toggles
- **Deterministic seeding**: Fixed faker seed, SHA256-based deterministic GUIDs, identical data on re-runs
- **Anchor dates**: Month starts from 2026-12-01, UTC anchor at 2026-12-02 10:00:00Z

### Frontend

- `Frontend/MDMS.Web` - ASP.NET Core MVC/Razor pages (active UI)
  - Shared layout: header, sidebar, theme toggle, development role switcher
  - Pages for End-user, Zone Admin, Enterprise Admin roles
  - Reads from API at `http://localhost:5000`

- `Frontend/MDMS.React` - Earlier prototype (not in active use)

- Pages by role:

  **End-user (5+ pages):** Dashboard, Bills, Bill Details, Meter Data, Alerts/Notifications, Profile/Settings

  **Zone Admin (7 pages):** Dashboard, Meter Management, Meter Details, User Management, Reports, Alerts, Settings

  **Enterprise Admin (9 pages):** Dashboard, Zone Management, Zone Details, Meter Management, User/Role Management, Reports, Alerts, Audit Logs, Settings

### Key Files

- `docs/Plan.md` - Detailed work plan with 6 stages
- `docs/api-contract.md` - Full REST API contract (230 lines)
- `README.md` - Setup and run instructions
- `Backend/MDMS.API/Program.cs` - API startup configuration
- `Backend/MDMS.Infrastructure/Persistence/ApplicationDbContext.cs` - EF Core context with 23 DbSets
- `Backend/MDMS.Infrastructure/Persistence/Seed/MdmsSeedData.cs` - Idempotent seed generator
- `Backend/MDMS.Infrastructure/Persistence/Seed/DatabaseInitializer.cs` - Migration + seed orchestrator

## Status

- **Codebase scanned**: Complete
- **Architecture documented**: Yes
- **API contract**: Fully defined in `docs/api-contract.md`
- **Data model**: 15 entities with enums, domain rules enforced
- **Seed data**: Comprehensive Phase 1 data (5 zones, 65 users, ~75 meters, 720 bills, 720 billdays, 25 alerts, 25 notifications, 36 audit logs)
- **Frontend**: Razor UI with role-based pages
- **Tests**: `Tests/MDMS.Tests/` directory exists
- **No status.md** previously existed in repository

## Todo

- Verify all 14 API controllers are implemented
- Check all use case services in `MDMS.Application/UseCases/`
- Review seed data generation script patterns (deterministic GUIDs, fixed anchor dates)
- Validate frontend page implementation against plan
- Understand API pagination (`_page` / `_per_page` vs wrapper differences per JSON Server version)