import { Suspense } from 'react';
import { createBrowserRouter, Navigate } from 'react-router-dom';
import { HomeRedirect, LoginRedirect } from './AuthRedirects';
import { ProtectedRoute } from './ProtectedRoute';
import { SessionTimeout } from '../shared/layout/SessionTimeout';
import { PageLoader } from '../shared/components';
import { AppLayout } from '../shared/layout';
import ServerErrorPage from '../shared/pages/ServerErrorPage';
import {
  AccessDeniedPage,
  DevMailboxPage,
  EndUserAlertsPage,
  EndUserBillDetailsPage,
  EndUserPayBillPage,
  EndUserBillsPage,
  EndUserDashboardPage,
  EndUserMeterDataPage,
  EnterpriseAlertsPage,
  EnterpriseAuditLogsPage,
  EnterpriseDashboardPage,
  EnterpriseMetersPage,
  EnterprisePermissionsPage,
  EnterpriseReportsPage,
  EnterpriseSettingsPage,
  EnterpriseUsersPage,
  EnterpriseZoneDetailsPage,
  EnterpriseZonesPage,
  ForgotPasswordPage,
  LoginPage,
  MaintenancePage,
  NotFoundPage,
  ProfilePage,
  ResetPasswordPage,
  SessionExpiredPage,
  ZoneAlertsPage,
  ZoneDashboardPage,
  ZoneMeterDetailsPage,
  ZoneMetersPage,
  ZoneReportsPage,
  ZoneSettingsPage,
  ZoneUsersPage,
} from './lazyPages';

export const router = createBrowserRouter([
  {
    path: '/',
    element: <SessionTimeout />,
    errorElement: <ServerErrorPage />,
    children: [
      {
        index: true,
        element: <HomeRedirect />,
      },
      {
        path: 'login',
        element: (
          <LoginRedirect>
            <Suspense fallback={<PageLoader />}>
              <LoginPage />
            </Suspense>
          </LoginRedirect>
        ),
      },
      {
        path: 'forgot-password',
        element: (
          <Suspense fallback={<PageLoader />}>
            <ForgotPasswordPage />
          </Suspense>
        ),
      },
      {
        path: 'reset-password/:token',
        element: (
          <Suspense fallback={<PageLoader />}>
            <ResetPasswordPage />
          </Suspense>
        ),
      },
      {
        path: 'setup-password',
        element: (
          <Suspense fallback={<PageLoader />}>
            <ResetPasswordPage mode="setup" />
          </Suspense>
        ),
      },
      {
        path: 'session-expired',
        element: (
          <Suspense fallback={<PageLoader />}>
            <SessionExpiredPage />
          </Suspense>
        ),
      },
      {
        path: 'dev/mailbox',
        element: (
          <Suspense fallback={<PageLoader />}>
            <DevMailboxPage />
          </Suspense>
        ),
      },
      {
        path: 'maintenance',
        element: (
          <Suspense fallback={<PageLoader />}>
            <MaintenancePage />
          </Suspense>
        ),
      },
      {
        path: 'access-denied',
        element: (
          <Suspense fallback={<PageLoader />}>
            <AccessDeniedPage />
          </Suspense>
        ),
      },
      {
        element: <ProtectedRoute />,
        children: [
          {
            element: <AppLayout />,
            errorElement: <ServerErrorPage />,
            children: [
              { path: 'profile', element: <ProfilePage /> },
              {
                element: <ProtectedRoute allowedRoles={['end-user']} />,
                children: [
                  {
                    path: 'user',
                    children: [
                      { index: true, element: <Navigate to="/user/dashboard" replace /> },
                      { path: 'dashboard', element: <EndUserDashboardPage /> },
                      { path: 'bills', element: <EndUserBillsPage /> },
                      { path: 'bills/:billId', element: <EndUserBillDetailsPage /> },
                      { path: 'bills/:billId/pay', element: <EndUserPayBillPage /> },
                      { path: 'meter-data', element: <EndUserMeterDataPage /> },
                      { path: 'alerts', element: <EndUserAlertsPage /> },
                    ],
                  },
                ],
              },
              {
                element: <ProtectedRoute allowedRoles={['zone']} />,
                children: [
                  {
                    path: 'zone',
                    children: [
                      { index: true, element: <Navigate to="/zone/dashboard" replace /> },
                      { path: 'dashboard', element: <ZoneDashboardPage /> },
                      { path: 'meters', element: <ZoneMetersPage /> },
                      { path: 'meters/:meterId', element: <ZoneMeterDetailsPage /> },
                      { path: 'users', element: <ZoneUsersPage /> },
                      { path: 'reports', element: <ZoneReportsPage /> },
                      { path: 'alerts', element: <ZoneAlertsPage /> },
                      { path: 'settings', element: <ZoneSettingsPage /> },
                    ],
                  },
                ],
              },
              {
                element: <ProtectedRoute allowedRoles={['enterprise']} />,
                children: [
                  {
                    path: 'enterprise',
                    children: [
                      { index: true, element: <Navigate to="/enterprise/dashboard" replace /> },
                      { path: 'dashboard', element: <EnterpriseDashboardPage /> },
                      { path: 'zones', element: <EnterpriseZonesPage /> },
                      { path: 'zones/:zoneId', element: <EnterpriseZoneDetailsPage /> },
                      { path: 'meters', element: <EnterpriseMetersPage /> },
                      { path: 'users', element: <EnterpriseUsersPage /> },
                      { path: 'reports', element: <EnterpriseReportsPage /> },
                      { path: 'alerts', element: <EnterpriseAlertsPage /> },
                      { path: 'audit-logs', element: <EnterpriseAuditLogsPage /> },
                      { path: 'permissions', element: <EnterprisePermissionsPage /> },
                      { path: 'settings', element: <EnterpriseSettingsPage /> },
                    ],
                  },
                ],
              },
            ],
          },
        ],
      },
      {
        path: '*',
        element: (
          <Suspense fallback={<PageLoader />}>
            <NotFoundPage />
          </Suspense>
        ),
      },
    ],
  },
]);
