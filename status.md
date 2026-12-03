# MDMS Backend Migration Status

> Last audited: 2026-12-04

## 1. Summary

| Metric | Count | Notes |
|---|---:|---|
| **React `.NET` Backend call sites** (`backendHttp` / `getJson*` / `postJson` / `putJson` / `patchJson`) | **55** across **22 files** | Covers Auth, Bills, Customers CRUD, Zones reads, Meters & Readings reads, Alerts reads, Audit Logs reads, Dashboards, Reports, Notifications reads, Zone/Enterprise/Profile Settings reads, Zone Settings `PUT`, and Mails read/delete |
| **React `json-server` call sites** (`http.*`) | **27** across **15 files** | Remaining mutations/writes without `.NET` endpoints yet (plus `listQuery.ts` / `fetchJsonServerPage` utility) |
| **Implemented `.NET` API endpoints** (`Backend/MDMS.API/Controllers/`) | **34** across **13 controllers** | See Section 3 |
| **Remaining `.NET` API endpoints needed** | **~17 endpoints** | See Section 4 |

---

## 2. React Frontend Endpoints by Backend

### A. Wired to `.NET` Backend (`http://localhost:5000`)

| Area / File | Function(s) | `.NET` Endpoint |
|---|---|---|
| **Auth** (`features/auth/services/authService.ts`) | `login`, `changePassword`, `forgotPassword`, `validateResetToken`, `resetPassword` | `POST /api/auth/login`, `POST /api/auth/change-password`, `POST /api/auth/forgot-password`, `GET /api/auth/reset-password/:token/validate`, `POST /api/auth/reset-password` |
| **End-User Bills** (`features/end-user/services/billService.ts`) | `getUserBills`, `getBillById`, `getLatestBill`, `getOutstandingBills` | `GET /api/bills`, `GET /api/bills/:id` |
| **End-User Consumption** (`features/end-user/services/consumptionService.ts`) | `getConsumptionSeries` | `GET /api/meters`, `GET /api/meters/:id/readings` |
| **End-User Profile (read)** (`features/end-user/services/profileService.ts`) | `getUserProfile` | `GET /api/settings/users/:userId/profile` |
| **End-User Meters** (`features/end-user/services/meterService.ts`) | `getUserMeters` | `GET /api/meters` |
| **Zone Dashboard** (`features/zone/services/zoneDashboardService.ts`) | `getZoneById`, `getZoneConsumptionTrend`, `getZoneKpiSummary`, `getZoneDashboardOverview` | `GET /api/zones/:id`, `GET /api/dashboard/zone/:zoneId`, `GET /api/meters`, `GET /api/alerts` |
| **Zone Alerts (read)** (`features/zone/services/zoneAlertService.ts`) | `getZoneOpenAlertCount`, `getZoneAlertsPage`, `getZoneAlertById` | `GET /api/alerts`, `GET /api/alerts/:id` |
| **Zone Meters (read)** (`features/zone/services/zoneMeterService.ts`) | `getZoneMetersPage`, `getZoneMeterById`, `getZoneMeterReadings` | `GET /api/meters`, `GET /api/meters/:id`, `GET /api/meters/:id/readings` |
| **Zone Users (full CRUD)** (`features/zone/services/zoneUserService.ts`) | `getZoneUsersPage`, `getZoneUserById`, `getZoneUserDetails`, `createZoneCustomer`, `updateZoneUser`, `updateZoneUserStatus` | `GET /api/customers`, `GET /api/customers/:id`, `POST /api/customers`, `PUT /api/customers/:id`, `PATCH /api/customers/:id/status` |
| **Zone Reports** (`features/zone/services/zoneReportService.ts`) | `getZoneMeterOptions`, `getZoneUsageTrend`, `getZoneReportSummary`, `getZoneBillingSummary` | `GET /api/meters`, `GET /api/meters/:id/readings`, `GET /api/bills` |
| **Zone Settings** (`features/zone/services/zoneSettingsService.ts`) | `getZoneSettings`, `updateZoneSettings` | `GET /api/settings/zones/:zoneId`, `PUT /api/settings/zones/:zoneId` |
| **Zone Service** (`features/zone/services/zoneService.ts`) | `getZoneMeters`, `getZoneUsers` | `GET /api/meters`, `GET /api/users` |
| **Enterprise Dashboard** (`features/enterprise/services/enterpriseDashboardService.ts`) | `getEnterpriseConsumptionTrend`, `getEnterpriseKpiSummary`, `getEnterpriseZoneComparison`, `getEnterpriseZoneConsumptionHeatmap`, `getEnterpriseDashboardOverview` | `GET /api/zones`, `GET /api/meters`, `GET /api/users`, `GET /api/alerts`, `GET /api/bills`, `GET /api/meters/:id/readings` |
| **Enterprise Zones (read)** (`features/enterprise/services/enterpriseZoneService.ts`) | `getEnterpriseZonesPage`, `getEnterpriseZoneById`, `getEnterpriseZoneDetails` | `GET /api/zones`, `GET /api/zones/:id`, `GET /api/dashboard/zone/:zoneId` |
| **Enterprise Meters (read)** (`features/enterprise/services/enterpriseMeterService.ts`) | `getEnterpriseMetersPage`, `getEnterpriseMeterById` | `GET /api/meters`, `GET /api/meters/:id` |
| **Enterprise Users (read)** (`features/enterprise/services/enterpriseUserService.ts`) | `getEnterpriseUsersPage`, `getEnterpriseUserStatusCounts` | `GET /api/users`, `GET /api/dashboard/enterprise` |
| **Enterprise Alerts (read)** (`features/enterprise/services/enterpriseAlertService.ts`) | `getEnterpriseOpenAlertCount`, `getEnterpriseAlertsPage`, `getEnterpriseAlertById` | `GET /api/alerts`, `GET /api/alerts/:id` |
| **Enterprise Audit Logs (read)** (`features/enterprise/services/enterpriseAuditService.ts`) | `getEnterpriseAuditLogsPage` | `GET /api/audit-logs` |
| **Enterprise Reports** (`features/enterprise/services/enterpriseReportService.ts`) | `getEnterpriseConsumptionReportTrend`, `getEnterpriseZoneComparisonReport`, `getEnterpriseBillingReport`, `getEnterpriseReportOverview` | `GET /api/zones`, `GET /api/meters`, `GET /api/bills`, `GET /api/alerts`, `GET /api/meters/:id/readings` |
| **Enterprise Settings (read)** (`features/enterprise/services/enterpriseSettingsService.ts`) | `getEnterpriseSettings`, `getEnterpriseAdminProfile` | `GET /api/settings/enterprise`, `GET /api/settings/users/:userId/profile` |
| **Enterprise Service** (`features/enterprise/services/enterpriseService.ts`) | `getEnterpriseZones`, `getEnterpriseUsers` | `GET /api/zones`, `GET /api/users` |
| **Notifications (read)** (`shared/services/notificationService.ts`) | `getUserNotifications`, `getUnreadNotificationCount` | `GET /api/notifications` |
| **Mailbox (read/update/delete)** (`services/mailService.ts`) | `getMails`, `markMailAsRead`, `deleteMail` | `GET /api/mails`, `PATCH /api/mails/:id/read`, `DELETE /api/mails/:id` |
| **Shared Reading Analytics** (`services/readingAnalytics.ts`) | `getMeterReadings`, `getMeterConsumptionChart` | `GET /api/meters/:id/readings` |
| **Shared Table Query** (`services/tableQuery.ts`) | `fetchBackendTablePage` | `/api/*` |
| **Typed API Clients** (`services/api/*.ts`) | `healthApi`, `zonesApi`, `customersApi`, `metersApi`, `alertsApi` | `/api/health`, `/api/zones`, `/api/customers`, `/api/meters`, `/api/alerts` |

---

### B. Still Wired to `json-server` (`http://localhost:3000`)

All remaining `http.*` calls are either **write/mutation operations** whose `.NET` endpoints are not yet implemented, or legacy pagination helpers:

| Area / File | Function(s) | `json-server` Endpoint | Reason Still on `json-server` |
|---|---|---|---|
| **End-User Profile (write)** (`features/end-user/services/profileService.ts`) | `updateUserProfile`, `updateNotificationPreferences` | `PATCH /users/:id` | No `PUT/PATCH /api/settings/users/:userId/profile` in `.NET` |
| **Zone Alerts (write)** (`features/zone/services/zoneAlertService.ts`) | `updateZoneAlertStatus`, `acknowledgeZoneAlert`, `resolveZoneAlert` | `PATCH /alerts/:id` | No `PATCH /api/alerts/:id` in `.NET` |
| **Zone Meters (write)** (`features/zone/services/zoneMeterService.ts`) | `createMeter`, `updateMeter`, `updateMeterStatus` | `GET/PATCH /meterIdCounter`, `GET/POST /meters`, `PATCH /meters/:id` | No `POST/PUT/PATCH /api/meters` in `.NET` |
| **Zone Admin Profile** (`features/zone/services/zoneSettingsService.ts`) | `getZoneAdminProfile`, `updateZoneAdminProfile` | `GET /zones/:id`, `GET /users/:id`, `PATCH /users/:id` | No `GET/PUT /api/users/:id` in `.NET` |
| **Enterprise Alerts (write)** (`features/enterprise/services/enterpriseAlertService.ts`) | `updateEnterpriseAlertStatus`, `acknowledgeEnterpriseAlert`, `resolveEnterpriseAlert` | `PATCH /alerts/:id` | No `PATCH /api/alerts/:id` in `.NET` |
| **Enterprise Meters (write)** (`features/enterprise/services/enterpriseMeterService.ts`) | `updateEnterpriseMeter` | `PATCH /meters/:id` | No `PUT/PATCH /api/meters/:id` in `.NET` |
| **Enterprise Zones (write)** (`features/enterprise/services/enterpriseZoneService.ts`) | `createZone`, `updateZone`, `updateZoneStatus` | `POST /zones`, `GET /users/:id`, `PATCH /zones/:id` | No `POST/PUT/PATCH /api/zones` in `.NET` |
| **Enterprise Users (write/by-id)** (`features/enterprise/services/enterpriseUserService.ts`) | `getEnterpriseUserById`, `updateEnterpriseUser` | `GET /users/:id`, `PATCH /users/:id` | No `GET/PUT/PATCH /api/users/:id` in `.NET` |
| **Enterprise Audit Logs (by-id/write)** (`features/enterprise/services/enterpriseAuditService.ts`) | `getEnterpriseAuditLogById`, `createEnterpriseAuditLog` | `GET /auditLogs/:id`, `POST /auditLogs` | No `GET /api/audit-logs/:id` or `POST /api/audit-logs` in `.NET` |
| **Enterprise Settings (write)** (`features/enterprise/services/enterpriseSettingsService.ts`) | `updateEnterpriseSettings`, `updateEnterpriseAdminProfile` | `PATCH /settings/enterprise`, `PATCH /users/:id` | No `PUT /api/settings/enterprise` or `PUT /api/users/:id` in `.NET` |
| **Notifications (write)** (`shared/services/notificationService.ts`) | `markNotificationAsRead` | `PATCH /notifications/:id` | No `PATCH /api/notifications/:id/read` in `.NET` |
| **Mailbox (write)** (`services/mailService.ts`) | `sendMailMessage` | `POST /mails` | No `POST /api/mails` in `.NET` |
| **Audit Service (write)** (`services/auditService.ts`) | `recordAuditEvent` | `POST /auditLogs` | No `POST /api/audit-logs` in `.NET` |
| **Legacy Query Helpers** (`services/listQuery.ts`, `services/tableQuery.ts`) | `fetchListPage`, `fetchJsonServerPage` | `GET /*` | Utility helpers for `json-server` |

---

## 3. Implemented `.NET` Backend Endpoints (34 Total)

| Controller | Route Prefix | Implemented Actions |
|---|---|---|
| `AuthController` | `/api/auth` | `POST login`, `POST forgot-password`, `GET reset-password/{token}/validate`, `POST reset-password`, `POST change-password`, `GET me` |
| `CustomersController` | `/api/customers` | `GET /`, `GET {id}`, `POST /`, `PUT {id:guid}`, `PATCH {id:guid}/status` |
| `SettingsController` | `/api/settings` | `GET zones/{zoneId:guid}`, `PUT zones/{zoneId:guid}`, `GET enterprise`, `GET users/{userId:guid}/profile` |
| `DashboardController` | `/api/dashboard` | `GET end-user`, `GET zone/{zoneId:guid}`, `GET enterprise` |
| `MailsController` | `/api/mails` | `GET /`, `PATCH {id:guid}/read`, `DELETE {id:guid}` |
| `MetersController` | `/api/meters` | `GET /`, `GET {id}`, `GET {id}/readings` |
| `AlertsController` | `/api/alerts` | `GET /`, `GET {id:guid}` |
| `BillsController` | `/api/bills` | `GET /`, `GET {id:guid}` |
| `ZonesController` | `/api/zones` | `GET /`, `GET {id}` |
| `AuditLogsController` | `/api/audit-logs` | `GET /` |
| `HealthController` | `/api/health` | `GET /` |
| `NotificationsController` | `/api/notifications` | `GET /` |
| `UsersController` | `/api/users` | `GET /` |

---

## 4. APIs Yet to Be Implemented in `.NET` Backend

To completely remove `json-server` from the React frontend, implement these endpoints in `Backend/MDMS.API`:

1. **Meters CRUD (`MetersController`)**
   - `POST /api/meters` — create a new meter (with auto-generated `M###` code)
   - `PUT /api/meters/{id:guid}` — update meter details
   - `PATCH /api/meters/{id:guid}/status` — activate / deactivate / set maintenance status
2. **Zones CRUD (`ZonesController`)**
   - `POST /api/zones` — create a zone (and initialize default `ZoneSettings`)
   - `PUT /api/zones/{id:guid}` — update zone details
   - `PATCH /api/zones/{id:guid}/status` — activate / deactivate zone
3. **Users CRUD (`UsersController`)**
   - `GET /api/users/{id:guid}` — get single user details
   - `POST /api/users` — create zone admin / enterprise user (with credential email)
   - `PUT /api/users/{id:guid}` — update user details
   - `PATCH /api/users/{id:guid}/status` — activate / deactivate user
4. **Alerts Status Updates (`AlertsController`)**
   - `PATCH /api/alerts/{id:guid}/status` (or `acknowledge` / `resolve`) — update alert status & timestamps
5. **Settings & Profile Updates (`SettingsController`)**
   - `PUT /api/settings/enterprise` — update enterprise settings
   - `PUT /api/settings/users/{userId:guid}/profile` — update user profile and notification preferences
6. **Notifications Updates (`NotificationsController`)**
   - `PATCH /api/notifications/{id:guid}/read` — mark notification as read
7. **Audit Logs (`AuditLogsController`)**
   - `GET /api/audit-logs/{id:guid}` — get single audit log entry
   - `POST /api/audit-logs` — record client-initiated audit log (or generate audit logs server-side on all mutations)
8. **Dev Mailbox (`MailsController`)** *(optional if all emails are sent server-side)*
   - `POST /api/mails` — store dev mailbox preview message
