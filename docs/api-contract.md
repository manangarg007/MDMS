# MDMS REST API Contract

Base URL (Development): `http://localhost:5000` (Swagger UI at `/swagger`)

Cookie-based browser refresh requests require the frontend origin in `Cors:AllowedOrigins`; the API enables credentialed CORS only for those configured origins. Deploy React and the API under the same site so the `SameSite=Lax` refresh cookie is sent.

## Authentication & Authorization
Send the JWT access token in the `Authorization` header:

```http
Authorization: Bearer <accessToken>
```

JWT claims:
- `sub` and `nameidentifier`: user `Guid`
- `jti`: token identifier
- `role`: `EndUser` | `ZoneAdmin` | `EnterpriseAdmin`
- `zoneId`: assigned zone `Guid` when the user has a zone

Names, email addresses and user codes are returned by the login/auth DTOs; they are not embedded in the access token.

### Auth Endpoints
- `POST /api/auth/login` (Anonymous)
  - Body: `{ "email": "string", "password": "string", "rememberMe": false }`
  - `200 OK`: `{ "accessToken": "string", "expiresAtUtc": "ISO-8601", "user": { "id", "code", "name", "email", "phone", "role", "status", "zoneId", "zoneName", "createdAtUtc" } }`
  - Access tokens expire after 10 minutes. Browser clients receive the rotating refresh token in an HttpOnly cookie; the Razor server receives it in its server-to-server response and keeps it in the protected auth ticket.
  - `401` (`code: "unknown-email"` | `"wrong-password"`), `403` (`code: "deactivated"`)
- `POST /api/auth/refresh` (Anonymous)
  - React sends an empty JSON body and uses the HttpOnly cookie. Razor sends `{ "refreshToken": "string" }` server-to-server.
  - `200 OK`: `{ "accessToken": "string", "expiresAtUtc": "ISO-8601" }` for React; Razor also receives the rotated `refreshToken`, its expiry and persistence flag.
  - Each refresh token is single-use. Reuse revokes the token family. Refresh sessions expire after 30 days and are revoked at logout, password reset or password change.
- `POST /api/auth/logout` (Anonymous)
  - React uses the HttpOnly cookie; Razor sends `{ "refreshToken": "string" }`. Revokes the refresh-token family and clears the browser cookie -> `204 No Content`.
- `POST /api/auth/forgot-password` (Anonymous)
  - Body: `{ "email": "string" }`
  - `200 OK`: `{ "message": "If an account with that email exists, a password reset link has been sent." }`
- `GET /api/auth/reset-password/{token}/validate` (Anonymous)
  - `200 OK`: `{ "valid": true|false, "reason": null | "not-found" | "used" | "expired" }`
- `POST /api/auth/reset-password` (Anonymous)
  - Body: `{ "token": "string", "newPassword": "string" }` -> `204 No Content`
- `POST /api/auth/change-password` (Authenticated)
  - Body: `{ "currentPassword": "string", "newPassword": "string" }` -> `204 No Content`
- `GET /api/auth/me` (Authenticated) -> `200 OK` (`AuthUserDto`)
- `GET /api/mails`, `PATCH /api/mails/{id}/read`, `DELETE /api/mails/{id}` (Dev mailbox preview)

---

## Common Pagination & Envelope (`PagedResult<T>`)

List endpoints accept:
- `page` (default `1`, `>= 1`)
- `pageSize` (default `10`–`20`, max `100`)
- `search` (optional string)
- `sortBy` (resource-specific allowed field)
- `sortDirection`: `asc` | `desc`

Response shape:
```json
{
  "items": [],
  "totalCount": 0,
  "page": 1,
  "pageSize": 10,
  "totalPages": 0
}
```

---

## Meters (`/api/meters`)

### Read
- `GET /api/meters?zoneId=&ownerId=&page=1&pageSize=10&search=&status=&tariffCategory=&sortBy=&sortDirection=asc`
  - `EndUser`: automatically scoped to own `ownerId`.
  - `ZoneAdmin`: automatically scoped to own `zoneId` (`403` if querying another zone).
  - `EnterpriseAdmin`: can query across all zones.
- `GET /api/meters/{id}` -> `MeterDetailsDto`
- `GET /api/meters/{id}/readings?fromUtc=&toUtc=&page=1&pageSize=50` -> `PagedResult<MeterReadingDto>`

### Write (`ZoneAdmin` or `EnterpriseAdmin`)
- `POST /api/meters` -> `201 Created` (`MeterDto`)
  ```json
  {
    "meterNumber": "MTR-9001",
    "ownerId": "guid",
    "zoneId": "guid-or-null-for-zone-admin",
    "address": "12 MG Road",
    "installedDate": "2026-12-01",
    "tariffCategory": "Residential",
    "lastReading": 0,
    "status": "Active"
  }
  ```
- `PUT /api/meters/{id}` -> `200 OK` (`MeterDto`)
  ```json
  {
    "meterNumber": "MTR-9001",
    "ownerId": "guid",
    "zoneId": "guid-or-null",
    "address": "12 MG Road",
    "installedDate": "2026-12-01",
    "tariffCategory": "Commercial",
    "lastReading": 120.5
  }
  ```
- `PATCH /api/meters/{id}/status` -> `200 OK` (`MeterDto`)
  ```json
  { "status": "Active" }
  ```
  (`status`: `Active` | `Deactivated` | `Maintenance`)
- `POST /api/meters/bulk-deactivate` -> `200 OK` (`{ "updatedCount": 2, "updatedIds": ["guid", ...] }`)
  ```json
  { "meterIds": ["guid1", "guid2"] }
  ```
- `POST /api/meters/import` -> `200 OK` (`{ "importedCount": 2, "items": [MeterDto, ...] }`)
  ```json
  { "items": [CreateMeterRequest, ...] }
  ```
  Validates all rows before saving; returns `400 ValidationProblemDetails` with `items[i].field` keys if any row fails.
- `POST /api/meters/import/validate` accepts `{ "rows": [MeterCsvRow, ...] }` and returns the existing `CsvImportValidationResult` with per-row errors. It does not save records.
- `POST /api/meters/import/csv` accepts the same request and returns the existing `CsvImportResult` (`importedCount`, `skippedCount`). Valid rows are imported; invalid rows are skipped and listed by the validation route. All accepted meters are saved in one database transaction; if that transaction fails, none of the accepted meters are committed. A Zone Admin's assigned zone is taken from the authenticated claims.

---

## Customers (`/api/customers`)

- `GET /api/customers?zoneId=&page=1&pageSize=10&search=&status=&sortBy=&sortDirection=asc` (`ZoneAdmin` scoped to own zone)
- `GET /api/customers/{id}` -> `CustomerDetailsDto`
- `POST /api/customers` (`ZoneAdmin` only — Enterprise cannot add customers) -> `201 Created` (`CustomerDto`)
  ```json
  { "name": "Aarav Sharma", "email": "aarav@example.com", "phone": "+91-98450-11111" }
  ```
  Automatically assigns the ZoneAdmin's zone, creates a hashed temporary password, and sends a credentials email.
- `POST /api/customers/import` (`ZoneAdmin` only) -> `200 OK` (`{ "importedCount": 2, "items": [CustomerDto, ...] }`)
  ```json
  { "items": [{ "name": "...", "email": "...", "phone": "..." }] }
  ```
- `POST /api/customers/import/validate` accepts `{ "rows": [CustomerCsvRow, ...] }` and returns the existing `CsvImportValidationResult` with per-row errors. It does not save records.
- `POST /api/customers/import/csv` accepts the same request and returns the existing `CsvImportResult` (`importedCount`, `skippedCount`). Valid rows are imported; invalid rows are skipped and listed by the validation route. All accepted customers are saved in one database transaction; if that transaction fails, none of the accepted customers are committed. The Zone Admin's assigned zone is taken from the authenticated claims.
- `PUT /api/customers/{id}` (`ZoneAdmin` or `EnterpriseAdmin`) -> `200 OK` (`CustomerDto`)
- `PATCH /api/customers/{id}/status` (`ZoneAdmin` or `EnterpriseAdmin`) -> `200 OK` (`CustomerDto`)
  ```json
  { "status": "Deactivated" }
  ```

---

## Zones (`/api/zones`, EnterpriseAdmin only for mutations)

- `GET /api/zones` -> `PagedResult<ZoneDto>` (`EnterpriseAdmin`)
- `GET /api/zones/{id}` -> `ZoneDetailsDto` (`EnterpriseAdmin` or own `ZoneAdmin`)
- `GET /api/zones/{id}/deactivation-impact` (`EnterpriseAdmin`) -> `{ "zoneId", "zoneName", "totalMeters", "activeMeters", "customerCount" }`
- `POST /api/zones` (`EnterpriseAdmin`) -> `201 Created` (`ZoneDto`)
  - Assign existing `adminId` OR supply `adminName` + `adminEmail` (+ optional `adminPhone`) to create a new `ZoneAdmin` and send credentials email.
- `PUT /api/zones/{id}` (`EnterpriseAdmin`) -> `200 OK` (`ZoneDto`)
- `PATCH /api/zones/{id}/status` (`EnterpriseAdmin`) -> `200 OK` (`ZoneDto`)
  ```json
  { "status": "Deactivated" }
  ```

---

## Users (`/api/users`, EnterpriseAdmin only for mutations)

- `GET /api/users` -> `PagedResult<UserDto>` (`EnterpriseAdmin` all; `ZoneAdmin` scoped to customers in own zone)
- `PUT /api/users/{id}` (`EnterpriseAdmin`) -> `200 OK` (`UserDto`)
- `PATCH /api/users/{id}/status` (`EnterpriseAdmin`) -> `200 OK` (`UserDto`)
  ```json
  { "status": "Deactivated" }
  ```
  (Enterprise does not expose `POST /api/users` for adding customers.)

---

## Bills & Razorpay Payments

- `POST /api/billing/generate` (`ZoneOrEnterprise`) accepts `{ "meterId": "guid", "billingMonth": "YYYY-MM" }` and returns `201 Created` (`BillDetailsDto`). A meter/month pair can only be generated once.
- `GET /api/billing/tariff` (`Authenticated`) returns the active `TariffDto`.
- `GET /api/bills` and `GET /api/bills/{id}` preserve the existing bill read scopes: End Users see their own bills, Zone Admins see bills in their assigned zone, and Enterprise Admins see organization bills.
- Bill details and PDFs show the recorded slab breakdown. If the original bill has no slab breakdown, `tariffBreakdown.isReference` identifies the current rates as a reference. The historical bill amount remains authoritative. The deprecated scalar `tariffRatePerKwh` stays in the JSON contract with a value of zero.
- `POST /api/bills/{billId}/payments/razorpay/order` (`EndUser` bill owner only) creates an INR order using server-configured Razorpay test credentials. The request is `{ "idempotencyKey": "guid" }`; the response supplies the public test Key ID, amount in paise, currency and Razorpay order ID for Standard Checkout.
- `POST /api/payments/razorpay/verify` (`EndUser` only) verifies the Checkout signature on the server, fetches the Razorpay payment and confirms its order, amount, currency and captured status before marking the bill paid.
- `POST /api/payments/razorpay/failure` (`EndUser` only) records a failed attempt only after Razorpay confirms the payment failed.
- `GET /api/bills/{billId}/payments` (`EndUser` bill owner only) returns the bill's payment attempts, newest first.
- `GET /api/payments` (`EndUser` only) returns the authenticated user's payment attempts, newest first.
- `GET /api/payments/{transactionId}/receipt` (`EndUser` transaction owner only) downloads a PDF receipt for a successful transaction.

The API applies the configured flat late fee of Rs 25 once when checkout starts after the due date on an unpaid bill. It records the bill amount, fee, and total on each payment attempt. A pending order with an outdated amount requires reconciliation before another order can be issued for that bill. Payment history records the amounts quoted or charged at the time.

Configure only Razorpay test credentials on the API using `Razorpay__KeyId` and `Razorpay__KeySecret` environment variables or local user-secrets. `KeyId` must begin with `rzp_test_`; live keys are rejected. Never commit either credential.

---

## Settings & Profile (`/api/settings`)

- `GET /api/settings/zones/{zoneId}` -> `ZoneSettingsDto`
- `PUT /api/settings/zones/{zoneId}` (`ZoneAdmin` own zone or `EnterpriseAdmin`) -> `200 OK` (`ZoneSettingsDto`)
- `GET /api/settings/enterprise` -> `EnterpriseSettingsDto`
- `PUT /api/settings/enterprise` (`EnterpriseAdmin`) -> `200 OK` (`EnterpriseSettingsDto`)
- `GET /api/settings/users/{userId}/profile` -> `UserProfileDto`
- `PUT /api/settings/users/{userId}/profile` (Self or `EnterpriseAdmin`) -> `200 OK` (`UserProfileDto`)
- `PUT /api/settings/users/{userId}/notification-preferences` (Self or `EnterpriseAdmin`) -> `200 OK` (`UserNotificationPreferenceDto`)
- `GET /api/settings/me/preferences` and `PATCH /api/settings/me/preferences` read/update the authenticated user's language and theme preferences.

---

## Notifications & Alerts (`/api/notifications`, `/api/alerts`)

- `GET /api/notifications?userId=&unreadOnly=&page=1&pageSize=20` -> `PagedResult<NotificationDto>`
- `GET /api/notifications/unread-count?userId=` -> `{ "unreadCount": 3 }`
- `PATCH /api/notifications/{id}/read` (Authenticated owner) -> `200 OK` (`NotificationDto`)
- `PATCH /api/notifications/read-all` (Authenticated user) -> `200 OK` (`{ "updatedCount": 3 }`)
- `GET /api/alerts?zoneId=&meterId=&severity=&status=&search=&page=1&pageSize=10&sortBy=&sortDirection=desc` -> `PagedResult<AlertDto>`
- `GET /api/alerts/{id}/pdf` downloads one alert as a PDF with the same scope checks as the alert detail endpoint.
- `PATCH /api/alerts/{id}/status` (`ZoneAdmin` own zone or `EnterpriseAdmin`) -> `200 OK` (`AlertDto`)
  ```json
  { "status": "Acknowledged" }
  ```

---

## Dashboards (`/api/dashboard`)

- `GET /api/dashboard/end-user?userId=&range=Day|Week|Month|Year` -> `EndUserDashboardDto`
- `GET /api/dashboard/zone/{zoneId}?range=Day|Week|Month|Year` -> `ZoneDashboardDto`
- `GET /api/dashboard/enterprise?year=&range=Day|Week|Month|Year` (`EnterpriseAdmin`) -> `EnterpriseDashboardDto`
  - `EndUserDashboardDto` includes user/zone/meter labels, sync time, current usage, bill totals, outstanding balance, last payment and `consumptionTrend`.
  - `ZoneDashboardDto` includes zone identity, meter/customer counts, usage totals, alert counts, `recentAlerts` and `consumptionTrend`.
  - `EnterpriseDashboardDto` includes zone/user totals, critical alerts, `recentCriticalAlerts`, `userBreakdown`, `consumptionTrend` and `zoneConsumption[]`. Each zone row includes `zoneId`, `zoneCode`, `zoneName`, `averageConsumptionKwh`, `totalConsumptionKwh`, `meterCount`, optional coordinates, `userCount`, `criticalAlerts`, `yearConsumptionKwh`, `rangeConsumptionKwh`, `activeMeters`, `tamperedMeters` and optional `topCriticalAlertRules`. React consumes a subset of these fields for its dashboards and map.

---

## Reports, map, and health endpoints used by React

- `GET /api/reports/consumption?fromDate=&toDate=&range=Day|Week|Month|Year&meterId=&zoneId=` (`Authenticated`) requires `fromDate`, `toDate` and `range`; returns `ConsumptionReportDto` with `buckets[]` of `{ label, value, previousValue }` chart points.
- `GET /api/reports/audit-logs?format=csv|pdf&userId=&status=&fromUtc=&toUtc=&search=&resource=&sortBy=&sortDirection=` (`EnterpriseAdmin`) downloads the requested audit export.
- `GET /api/zones/markers` (`ZoneAdmin` or `EnterpriseAdmin`) returns `ZoneMarkerDto[]`: `{ id, name, latitude, longitude, customerCount, monthlyConsumptionKwh, criticalAlertCount, topCriticalAlertRules }`.
- `GET /api/health` returns `{ status, service, utcTimestamp }` for local API availability checks.

Rules enforced on the server:
- Unique `meterNumber` (case-insensitive).
- Target zone must exist and be `Active`.
- Owner must exist, be an active `EndUser`, and belong to the target zone.
- `ZoneAdmin` can only create/update/toggle meters in their own `zoneId`.
- Every create/update/status change writes an `AuditLog` entry.

---

## Error Responses (`ProblemDetails` & `ValidationProblemDetails`)

### Standard Error (`400` / `401` / `403` / `404` / `500`)
```json
{
  "type": "about:blank",
  "title": "Access denied",
  "status": 403,
  "detail": "Zone administrators can only modify meters in their assigned zone.",
  "instance": "/api/meters/...",
  "traceId": "...",
  "code": "optional-machine-code"
}
```

### Field-Level Validation Error (`400 Bad Request`)
```json
{
  "title": "One or more validation errors occurred.",
  "status": 400,
  "detail": "Meter business rules validation failed.",
  "instance": "/api/meters",
  "traceId": "...",
  "errors": {
    "meterNumber": ["A meter with number 'MTR-9001' already exists."],
    "ownerId": ["Meter owner must belong to the same zone as the meter."]
  }
}
```
