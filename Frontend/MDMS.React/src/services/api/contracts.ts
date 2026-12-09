import type { AlertSeverity, AlertStatus, AuditLogStatus, BillStatus } from '../../shared/types';

export type ZoneStatus = "Active" | "Deactivated";
export type UserStatus = "Active" | "Deactivated";
export type UserRoleApi = "EndUser" | "ZoneAdmin" | "EnterpriseAdmin";
export type MeterStatus = "Active" | "Deactivated" | "Maintenance";
export type TariffCategory = "Residential" | "Commercial" | "Industrial";
export type SortDirection = "asc" | "desc";

export interface PagedResultDto<T> {
  readonly items: readonly T[];
  readonly totalCount: number;
  readonly page: number;
  readonly pageSize: number;
  readonly totalPages: number;
}

export interface ApiHealthDto {
  readonly status: string;
  readonly service: string;
  readonly utcTimestamp: string;
}

export interface ZoneDto {
  readonly id: string;
  readonly code: string;
  readonly name: string;
  readonly location: string;
  readonly pincode: string;
  readonly description: string;
  readonly latitude: number | null;
  readonly longitude: number | null;
  readonly adminId: string | null;
  readonly adminName: string | null;
  readonly totalMeters: number;
  readonly customerCount: number;
  readonly status: ZoneStatus;
  readonly concurrencyToken?: string;
}

export interface CustomerDto {
  readonly id: string;
  readonly code: string;
  readonly name: string;
  readonly email: string;
  readonly phone: string | null;
  readonly status: UserStatus;
  readonly zoneId: string | null;
  readonly zoneName: string | null;
  readonly meterCount: number;
  readonly createdAtUtc: string;
  readonly concurrencyToken?: string;
}

export interface MeterDto {
  readonly id: string;
  readonly code: string;
  readonly meterNumber: string;
  readonly ownerId: string;
  readonly ownerName: string;
  readonly zoneId: string;
  readonly zoneName: string;
  readonly address: string;
  readonly status: MeterStatus;
  readonly lastReading: number;
  readonly lastReadingAtUtc: string | null;
  readonly installedDate: string;
  readonly tariffCategory: TariffCategory;
  readonly concurrencyToken?: string;
}

export interface MeterReadingDto {
  readonly id: string;
  readonly meterId: string;
  readonly readingValue: number;
  readonly consumption: number;
  readonly readingTimestampUtc: string;
  readonly source: string;
  readonly notes: string | null;
}

export interface ZoneDetailsDto {
  readonly id: string;
  readonly code: string;
  readonly name: string;
  readonly location: string;
  readonly pincode: string;
  readonly description: string;
  readonly latitude: number | null;
  readonly longitude: number | null;
  readonly adminId: string | null;
  readonly adminName: string | null;
  readonly totalMeters: number;
  readonly activeMeters: number;
  readonly customerCount: number;
  readonly openAlerts: number;
  readonly status: ZoneStatus;
  readonly meters: readonly MeterDto[];
  readonly customers: readonly CustomerDto[];
  readonly concurrencyToken?: string;
}

export interface CustomerDetailsDto {
  readonly id: string;
  readonly code: string;
  readonly name: string;
  readonly email: string;
  readonly phone: string | null;
  readonly status: UserStatus;
  readonly zoneId: string | null;
  readonly zoneName: string | null;
  readonly createdAtUtc: string;
  readonly meters: readonly MeterDto[];
}

export interface MeterDetailsDto {
  readonly id: string;
  readonly code: string;
  readonly meterNumber: string;
  readonly ownerId: string;
  readonly ownerName: string;
  readonly ownerEmail: string | null;
  readonly zoneId: string;
  readonly zoneName: string;
  readonly address: string;
  readonly status: MeterStatus;
  readonly lastReading: number;
  readonly lastReadingAtUtc: string | null;
  readonly installedDate: string;
  readonly tariffCategory: TariffCategory;
  readonly recentReadings: readonly MeterReadingDto[];
}

export interface ZoneQueryParams {
  readonly page?: number;
  readonly pageSize?: number;
  readonly search?: string;
  readonly status?: ZoneStatus;
  readonly adminId?: string;
  readonly sortBy?: string;
  readonly sortDirection?: SortDirection;
}

export interface CustomerQueryParams {
  readonly zoneId?: string;
  readonly page?: number;
  readonly pageSize?: number;
  readonly search?: string;
  readonly status?: UserStatus;
  readonly sortBy?: string;
  readonly sortDirection?: SortDirection;
}

export interface MeterQueryParams {
  readonly zoneId?: string;
  readonly ownerId?: string;
  readonly page?: number;
  readonly pageSize?: number;
  readonly search?: string;
  readonly status?: MeterStatus;
  readonly tariffCategory?: TariffCategory;
  readonly sortBy?: string;
  readonly sortDirection?: SortDirection;
}

export interface MeterReadingQueryParams {
  from?: string;
  to?: string;
  limit?: number;
  readonly fromUtc?: string;
  readonly toUtc?: string;
  readonly page?: number;
  readonly pageSize?: number;
}

export interface CreateZoneRequest {
  readonly name: string;
  readonly location: string;
  readonly pincode: string;
  readonly description?: string;
  readonly latitude: number | null;
  readonly longitude: number | null;
  readonly adminId?: string | null;
  readonly adminName?: string;
  readonly adminEmail?: string;
  readonly adminPhone?: string;
}

export interface UpdateZoneRequest {
  readonly name: string;
  readonly location: string;
  readonly pincode: string;
  readonly description?: string;
  readonly latitude: number | null;
  readonly longitude: number | null;
  readonly adminId?: string | null;
  readonly concurrencyToken?: string;
}

export interface SetZoneStatusRequest {
  readonly status: ZoneStatus;
  readonly concurrencyToken?: string;
}

export interface ZoneImpactDto {
  readonly zoneId: string;
  readonly zoneName: string;
  readonly totalMeters: number;
  readonly activeMeters: number;
  readonly customerCount: number;
}

export interface UserDto {
  readonly id: string;
  readonly code: string;
  readonly name: string;
  readonly email: string;
  readonly phone: string | null;
  readonly role: UserRoleApi;
  readonly status: UserStatus;
  readonly zoneId: string | null;
  readonly zoneName: string | null;
  readonly meterCount: number;
  readonly createdAtUtc: string;
  readonly deactivatedAtUtc: string | null;
  readonly concurrencyToken?: string;
}

export interface UserQueryParams {
  readonly zoneId?: string;
  readonly role?: UserRoleApi;
  readonly status?: UserStatus;
  readonly search?: string;
  readonly page?: number;
  readonly pageSize?: number;
  readonly sortBy?: string;
  readonly sortDirection?: SortDirection;
}

export interface UpdateUserRequest {
  readonly name: string;
  readonly email: string;
  readonly phone?: string | null;
  readonly zoneId?: string | null;
  readonly concurrencyToken?: string;
}

export interface SetUserStatusRequest {
  readonly status: UserStatus;
  readonly concurrencyToken?: string;
}

export interface CreateMeterRequest {
  readonly meterNumber: string;
  readonly ownerId: string;
  readonly zoneId?: string | null;
  readonly address: string;
  readonly installedDate: string;
  readonly tariffCategory: TariffCategory;
  readonly lastReading: number;
  readonly status?: MeterStatus;
}

export interface UpdateMeterRequest {
  readonly meterNumber: string;
  readonly ownerId: string;
  readonly zoneId?: string | null;
  readonly address: string;
  readonly installedDate: string;
  readonly tariffCategory: TariffCategory;
  readonly lastReading: number;
  readonly concurrencyToken?: string;
}

export interface SetMeterStatusRequest {
  readonly status: MeterStatus;
  readonly concurrencyToken?: string;
}
export interface TableListQuery<TSort extends string> {
  page: number;
  pageSize: number;
  search?: string;
  sortBy?: TSort;
  sortDirection?: SortDirection;
}

export type BillListSort = 'code' | 'billingMonth' | 'units' | 'amount' | 'generatedDate' | 'dueDate' | 'status' | 'userName';
export type AlertListSort = 'code' | 'title' | 'severity' | 'status' | 'createdAtUtc' | 'zoneName';
export type AuditLogListSort = 'code' | 'timestampUtc' | 'userName' | 'action' | 'resource' | 'status';

export interface BillListQuery extends TableListQuery<BillListSort> {
  status?: BillStatus;
  fromDate?: string;
  toDate?: string;
}

export interface AlertListQuery extends TableListQuery<AlertListSort> {
  zoneId?: string;
  severity?: AlertSeverity;
  status?: AlertStatus;
  isRead?: boolean;
}

export interface AuditLogListQuery extends TableListQuery<AuditLogListSort> {
  userId?: string;
  resource?: string;
  status?: AuditLogStatus;
  fromUtc?: string;
  toUtc?: string;
}

export interface CsvImportValidationError {
  readonly row: number;
  readonly column: string;
  readonly message: string;
}

export interface CsvImportValidationResult {
  readonly errors: readonly CsvImportValidationError[];
}

export type MeterCsvRow = Partial<Record<
  'meterNumber' | 'ownerId' | 'address' | 'installedDate' | 'tariffCategory' | 'lastReading' | 'status',
  string
>>;

export type CustomerCsvRow = Partial<Record<'name' | 'email' | 'phone', string>>;

export interface CsvImportResult {
  readonly importedCount: number;
  readonly skippedCount: number;
}

export interface CreateCustomerRequest {
  readonly name: string;
  readonly email: string;
  readonly phone?: string;
}
