import type {
  Alert,
  AuditLog,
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
  status: ZoneStatus;
  adminName?: string;
  totalMeters: number;
  activeMeters: number;
  tamperedMeters: number;
  totalUsers: number;
  monthlyConsumptionKwh: number;
  openAlerts: number;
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
  zoneId?: string;
  status?: UserStatus;
}

export type UpdateEnterpriseUserInput = Partial<
  Pick<User, 'name' | 'email' | 'phone' | 'role' | 'status' | 'zoneId' | 'zoneName'>
>;
