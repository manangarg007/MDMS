import { lazy } from 'react';

// Eagerly load the pages users visit as part of their normal daily workflow.
// This removes route-chunk waits from dashboards and primary role workspaces.
export { default as EndUserAlertsPage } from '../features/end-user/pages/AlertsPage';
export { default as EndUserBillsPage } from '../features/end-user/pages/BillsPage';
export { default as EndUserDashboardPage } from '../features/end-user/pages/Dashboard';
export { default as EndUserMeterDataPage } from '../features/end-user/pages/MeterDataPage';
export { default as EnterpriseAlertsPage } from '../features/enterprise/pages/EnterpriseAlertsPage';
export { default as EnterpriseDashboardPage } from '../features/enterprise/pages/EnterpriseDashboardPage';
export { default as EnterpriseMetersPage } from '../features/enterprise/pages/EnterpriseMetersPage';
export { default as EnterpriseUsersPage } from '../features/enterprise/pages/EnterpriseUsersPage';
export { default as EnterpriseZonesPage } from '../features/enterprise/pages/EnterpriseZonesPage';
export { default as ProfilePage } from '../shared/pages/ProfilePage';
export { default as ZoneAlertsPage } from '../features/zone/pages/ZoneAlertsPage';
export { default as ZoneDashboardPage } from '../features/zone/pages/ZoneDashboardPage';
export { default as ZoneMetersPage } from '../features/zone/pages/ZoneMetersPage';
export { default as ZoneUsersPage } from '../features/zone/pages/ZoneUsersPage';

export const AccessDeniedPage = lazy(() => import('../shared/pages/AccessDeniedPage'));
export const DevMailboxPage = lazy(() => import('../features/auth/pages/DevMailboxPage'));
export const EndUserBillDetailsPage = lazy(() => import('../features/end-user/pages/BillDetailsPage'));
export const EndUserPayBillPage = lazy(() => import('../features/end-user/pages/PayBillPage'));
export const EnterpriseAuditLogsPage = lazy(() => import('../features/enterprise/pages/EnterpriseAuditLogsPage'));
export const EnterprisePermissionsPage = lazy(() => import('../features/enterprise/pages/EnterprisePermissionsPage'));
export const EnterpriseReportsPage = lazy(() => import('../features/enterprise/pages/EnterpriseReportsPage'));
export const EnterpriseSettingsPage = lazy(() => import('../features/enterprise/pages/EnterpriseSettingsPage'));
export const EnterpriseZoneDetailsPage = lazy(() => import('../features/enterprise/pages/EnterpriseZoneDetailsPage'));
export const ForgotPasswordPage = lazy(() => import('../features/auth/pages/ForgotPasswordPage'));
export const LoginPage = lazy(() => import('../features/auth/pages/LoginPage'));
export const MaintenancePage = lazy(() => import('../shared/pages/MaintenancePage'));
export const NotFoundPage = lazy(() => import('../shared/pages/NotFoundPage'));
export const ResetPasswordPage = lazy(() => import('../features/auth/pages/ResetPasswordPage'));
export const SessionExpiredPage = lazy(() => import('../shared/pages/SessionExpiredPage'));
export const ZoneMeterDetailsPage = lazy(() => import('../features/zone/pages/ZoneMeterDetailsPage'));
export const ZoneReportsPage = lazy(() => import('../features/zone/pages/ZoneReportsPage'));
export const ZoneSettingsPage = lazy(() => import('../features/zone/pages/ZoneSettingsPage'));
