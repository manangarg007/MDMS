import type {
  Alert,
  AlertSeverity,
  AlertStatus,
  AuditLog,
  AuditLogStatus,
  ChartSeriesPoint,
  EnterpriseSettings,
  Meter,
  MeterStatus,
  SortOrder,
  TariffCategory,
  TimeRange,
  User,
  UserRole,
  UserStatus,
  Zone,
  ZoneStatus,
} from '../../../shared/types';

export interface EnterpriseDashboardSummary {
  totalZones: number;
  totalMeters: number;
  criticalAlerts: number;
}

export type EnterpriseZoneRecord = Zone;
export type EnterpriseMeterRecord = Meter;
export type EnterpriseUserRecord = User;
export type EnterpriseAlertRecord = Alert;
export type EnterpriseAuditLogRecord = AuditLog;
export type EnterpriseSettingsRecord = EnterpriseSettings;

export interface EnterpriseConsumptionSeries {
  id: string;
  scope: 'enterprise' | 'zone';
  scopeId: string;
  range: TimeRange;
  points: ChartSeriesPoint[];
}

export interface EnterpriseKpiSummary {
  totalZones: number;
  activeZones: number;
  totalMeters: number;
  activeMeters: number;
  inactiveMeters: number;
  maintenanceMeters: number;
  tamperedMeters: number;
  totalUsers: number;
  activeUsers: number;
  monthlyConsumptionKwh: number;
  previousMonthlyConsumptionKwh: number;
  monthlyRevenue: number;
  paidRevenue: number;
  outstandingRevenue: number;
  openAlerts: number;
  criticalAlerts: number;
  pendingAlerts: number;
}

export interface ZoneComparisonItem {
  zoneId: string;
  zoneName: string;
  latitude?: number;
  longitude?: number;
  status: ZoneStatus;
  adminName?: string;
  totalMeters: number;
  activeMeters: number;
  tamperedMeters: number;
  totalUsers: number;
  consumptionKwh: number;
  monthlyConsumptionKwh: number;
  openAlerts: number;
  criticalAlerts: number;
}

export interface EnterpriseDashboardOverview {
  kpis: EnterpriseKpiSummary;
  consumptionTrend: ChartSeriesPoint[];
  zoneComparison: ZoneComparisonItem[];
  recentCriticalAlerts: Alert[];
}

export interface EnterpriseZonesQuery {
  page?: number;
  limit?: number;
  sortBy?: string;
  sortOrder?: SortOrder;
  search?: string;
  status?: ZoneStatus;
  adminId?: string;
}

export interface CreateEnterpriseZoneInput {
  name: string;
  location: string;
  pincode: string;
  description?: string;
  adminId: string;
  adminName?: string;
  totalMeters?: number;
  status?: ZoneStatus;
}

export type UpdateEnterpriseZoneInput = Partial<Omit<Zone, 'id'>>;

export interface EnterpriseZoneDetails {
  zone: Zone;
  metersCount: number;
  activeMetersCount: number;
  usersCount: number;
  openAlertsCount: number;
  admin?: User;
  consumptionTrend: ChartSeriesPoint[];
}

export interface EnterpriseMetersQuery {
  page?: number;
  limit?: number;
  sortBy?: string;
  sortOrder?: SortOrder;
  search?: string;
  zoneId?: string;
  status?: MeterStatus | 'inactive' | 'tampered';
  tariffCategory?: TariffCategory;
}

export type UpdateEnterpriseMeterInput = Partial<Omit<Meter, 'id'>>;

export interface EnterpriseUsersQuery {
  page?: number;
  limit?: number;
  sortBy?: string;
  sortOrder?: SortOrder;
  search?: string;
  role?: UserRole;
  roleGroup?: 'admins' | 'consumers';
  zoneId?: string;
  status?: UserStatus;
}

export type UpdateEnterpriseUserInput = Partial<
  Pick<User, 'name' | 'email' | 'phone' | 'role' | 'status' | 'zoneId' | 'zoneName'>
>;

export interface EnterpriseReportQuery {
  zoneId?: string;
  range?: TimeRange;
  month?: string;
}

export interface EnterpriseZoneReportRow {
  zoneId: string;
  zoneName: string;
  status: ZoneStatus;
  totalMeters: number;
  activeMeters: number;
  totalConsumptionKwh: number;
  billedAmount: number;
  paidAmount: number;
  outstandingAmount: number;
  openAlerts: number;
}

export interface EnterpriseBillingMonthPoint {
  month: string;
  billedAmount: number;
  paidAmount: number;
  overdueAmount: number;
  pendingAmount: number;
  billCount: number;
}

export interface EnterpriseReportOverview {
  trend: ChartSeriesPoint[];
  zoneRows: EnterpriseZoneReportRow[];
  billingByMonth: EnterpriseBillingMonthPoint[];
  totalConsumptionKwh: number;
  totalBilledAmount: number;
  totalPaidAmount: number;
  totalOutstandingAmount: number;
}

export interface EnterpriseAlertsQuery {
  page?: number;
  limit?: number;
  sortBy?: string;
  sortOrder?: SortOrder;
  search?: string;
  zoneId?: string;
  meterId?: string;
  severity?: AlertSeverity;
  status?: AlertStatus | 'open';
}

export interface EnterpriseAuditLogsQuery {
  page?: number;
  limit?: number;
  sortBy?: string;
  sortOrder?: SortOrder;
  search?: string;
  userId?: string;
  status?: AuditLogStatus;
  from?: string;
  to?: string;
}

export interface CreateEnterpriseAuditLogInput {
  userId: string;
  userName: string;
  action: string;
  resource: string;
  status?: AuditLogStatus;
  timestamp?: string;
}

export type UpdateEnterpriseSettingsInput = Partial<Omit<EnterpriseSettings, 'id'>>;

export type UpdateEnterpriseAdminProfileInput = Partial<
  Pick<User, 'name' | 'email' | 'phone'>
>;

