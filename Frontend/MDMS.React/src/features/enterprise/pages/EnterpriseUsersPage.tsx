import { useTranslation } from 'react-i18next';
import axios from 'axios';
import { useCallback, useEffect, useMemo, useState } from 'react';
import type { FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { Cell, Pie, PieChart, Tooltip } from 'recharts';
import {
  ChartCard,
  ChartWrapper,
  ConfirmDialog,
  DataTable,
  Modal,
  PageHeader,
  StatusBadge,
  Tabs,
  useToast,
} from '../../../shared/components';
import type { DataTableFilter, DataTableServerConfig } from '../../../shared/components';
import { useFormSubmit } from '../../../shared/hooks/useFormSubmit';
import { useServerTable } from '../../../shared/hooks/useServerTable';
import type { TableColumn, TableRowAction } from '../../../shared/types';
import { isEmail as validateEmail, required } from '../../../shared/utils/validators';
import { ApiClientError } from '../../../services/http';
import type {
  UserDto,
  UserRoleApi,
  UserStatus,
  ZoneDto,
} from '../../../services/api/contracts';
import { setUserStatus, updateUser } from '../../../services/api/usersApi';
import { getZones } from '../../../services/api/zonesApi';
import { getEnterpriseUserStatusCounts } from '../services';

type UserActionKind = 'deactivate' | 'activate';
type UserGroupTab = 'all' | 'zone-admins' | 'consumers';

interface UserFormValues {
  name: string;
  email: string;
  phone: string;
  zoneId: string;
}

type UserFormField = keyof UserFormValues;

interface PendingUserAction {
  user: UserDto;
  kind: UserActionKind;
}

const ROLE_LABELS: Record<UserRoleApi, string> = {
  EnterpriseAdmin: 'Enterprise',
  ZoneAdmin: 'Zone Admin',
  EndUser: 'End-user',
};

const EMPTY_USER_FORM: UserFormValues = {
  name: '',
  email: '',
  phone: '',
  zoneId: '',
};

const STATUS_FILTER: DataTableFilter<UserDto> = {
  key: 'status',
  accessorKey: 'status',
  label: 'table.headers.status',
  options: [
    { label: 'Active', labelKey: 'common.active', value: 'Active' },
    { label: 'Inactive', labelKey: 'common.inactive', value: 'Deactivated' },
  ],
};

function createFormValues(user?: UserDto): UserFormValues {
  if (!user) return { ...EMPTY_USER_FORM };
  return {
    name: user.name,
    email: user.email,
    phone: user.phone ?? '',
    zoneId: user.zoneId ?? '',
  };
}

const USER_COLUMNS: TableColumn<UserDto>[] = [
  { key: 'code', accessorKey: 'code', header: 'columns.userId', sortable: true },
  { key: 'name', accessorKey: 'name', header: 'table.headers.name', sortable: true },
  { key: 'email', accessorKey: 'email', header: 'table.headers.email', sortable: true },
  {
    key: 'phone',
    accessorKey: 'phone',
    header: 'table.headers.phone',
    sortable: true,
    render: (user) => user.phone ?? '—',
  },
  {
    key: 'role',
    accessorKey: 'role',
    header: 'table.headers.role',
    sortable: true,
    render: (user) => (
      <span className="inline-flex rounded-md border border-[var(--border-subtle)] bg-[var(--bg-subtle)] px-2 py-0.5 text-xs font-medium text-[var(--text-primary)]">
        {ROLE_LABELS[user.role]}
      </span>
    ),
  },
  {
    key: 'status',
    accessorKey: 'status',
    header: 'table.headers.status',
    sortable: true,
    render: (user) => (
      <StatusBadge status={user.status === 'Deactivated' ? 'inactive' : 'active'} />
    ),
  },
];

const ZONE_COLUMN: TableColumn<UserDto> = {
  key: 'zoneName',
  accessorKey: 'zoneName',
  header: 'table.headers.zone',
  sortable: true,
  render: (user) => user.zoneName ?? user.zoneId ?? 'Organization-wide',
};

export default function EnterpriseUsersPage() {
  const { t } = useTranslation();
  const { showToast } = useToast();
  const [userGroup, setUserGroup] = useState<UserGroupTab>('all');
  const scope = useMemo(
    () =>
      userGroup === 'zone-admins'
        ? { role: 'ZoneAdmin' }
        : userGroup === 'consumers'
          ? { role: 'EndUser' }
          : undefined,
    [userGroup],
  );
  const table = useServerTable<UserDto>('/api/users', {
    pageSize: 10,
    sortField: 'name',
    sortOrder: 'asc',
    scope,
  });
  const [refreshKey, setRefreshKey] = useState(0);

  const [statusYear, setStatusYear] = useState(new Date().getFullYear());
  const [statusCounts, setStatusCounts] = useState({ active: 0, deactivated: 0 });
  const [statusCountsLoading, setStatusCountsLoading] = useState(true);
  const [statusCountsError, setStatusCountsError] = useState<string | null>(null);
  const [zones, setZones] = useState<ZoneDto[]>([]);

  const [editingUser, setEditingUser] = useState<UserDto | null>(null);
  const [formValues, setFormValues] = useState<UserFormValues>(() => createFormValues());
  const [fieldErrors, setFieldErrors] = useState<Partial<Record<UserFormField, string>>>({});
  const [pendingAction, setPendingAction] = useState<PendingUserAction | null>(null);
  const [isActionLoading, setIsActionLoading] = useState(false);

  const { setQuery: setTableQuery } = table;
  useEffect(() => {
    if (refreshKey > 0) {
      setTableQuery({});
    }
  }, [refreshKey, setTableQuery]);

  useEffect(() => {
    const controller = new AbortController();
    let cancelled = false;

    async function loadZones() {
      try {
        const result = await getZones(
          { page: 1, pageSize: 100, sortBy: 'name', sortDirection: 'asc' },
          controller.signal,
        );
        if (!cancelled) {
          setZones([...result.items]);
        }
      } catch (err: unknown) {
        if (cancelled || axios.isCancel(err) || controller.signal.aborted) {
          return;
        }
      }
    }

    void loadZones();

    return () => {
      cancelled = true;
      controller.abort();
    };
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    let cancelled = false;

    async function loadStatusCounts() {
      setStatusCountsLoading(true);
      setStatusCountsError(null);
      try {
        const counts = await getEnterpriseUserStatusCounts(statusYear, controller.signal);
        if (!cancelled) setStatusCounts(counts);
      } catch (err: unknown) {
        if (cancelled || axios.isCancel(err) || controller.signal.aborted) return;
        setStatusCountsError(err instanceof Error ? err.message : 'Unable to load user status counts.');
      } finally {
        if (!cancelled) setStatusCountsLoading(false);
      }
    }

    void loadStatusCounts();
    return () => {
      cancelled = true;
      controller.abort();
    };
  }, [statusYear]);

  const zoneFilter = useMemo<DataTableFilter<UserDto>>(
    () => ({
      key: 'zoneId',
      accessorKey: 'zoneId',
      label: 'table.headers.zone',
      placeholder: 'common.allZones',
      options: zones.map((zone) => ({
        label: `${zone.name} (${zone.code})`,
        value: zone.id,
      })),
    }),
    [zones],
  );

  const openEditModal = useCallback((user: UserDto) => {
    setEditingUser(user);
    setFormValues(createFormValues(user));
    setFieldErrors({});
  }, []);

  const closeEditModal = useCallback(() => {
    setEditingUser(null);
    setFieldErrors({});
  }, []);

  const { submit: submitEditUser, isSaving } = useFormSubmit(
    async () => {
      if (!editingUser) return;

      try {
        await updateUser(editingUser.id, {
          name: formValues.name.trim(),
          email: formValues.email.trim(),
          phone: formValues.phone.trim() || null,
          zoneId: editingUser.role === 'EnterpriseAdmin' ? null : formValues.zoneId || null,
          concurrencyToken: editingUser.concurrencyToken,
        });

        setEditingUser(null);
        setRefreshKey((current) => current + 1);
      } catch (err: unknown) {
        if (err instanceof ApiClientError && err.fieldErrors) {
          setFieldErrors(err.fieldErrors as Partial<Record<UserFormField, string>>);
        }
        throw err;
      }
    },
    {
      successMessage: 'User updated successfully.',
      errorMessage: 'Unable to update user.',
    },
  );

  function handleEditSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!editingUser) return;

    const errors: Partial<Record<UserFormField, string>> = {};
    const nameErr = required(formValues.name, 'Name');
    if (nameErr) errors.name = nameErr;

    const emailRequiredErr = required(formValues.email, 'Email');
    const emailFormatErr = emailRequiredErr ?? validateEmail(formValues.email);
    if (emailFormatErr) errors.email = emailFormatErr;

    if (Object.keys(errors).length > 0) {
      setFieldErrors(errors);
      return;
    }

    setFieldErrors({});
    void submitEditUser();
  }

  async function handleConfirmAction() {
    if (!pendingAction) return;
    setIsActionLoading(true);

    const { user, kind } = pendingAction;

    try {
      const nextStatus: UserStatus = kind === 'activate' ? 'Active' : 'Deactivated';
      await setUserStatus(user.id, { status: nextStatus, concurrencyToken: user.concurrencyToken });
      showToast({
        type: 'success',
        message: `User "${user.name}" ${kind === 'activate' ? 'activated' : 'deactivated'}.`,
      });
      setPendingAction(null);
      setRefreshKey((current) => current + 1);
    } catch (err: unknown) {
      const message = err instanceof Error ? err.message : 'Unable to update user status.';
      showToast({ type: 'error', message });
    } finally {
      setIsActionLoading(false);
    }
  }

  const rowActions = useMemo<TableRowAction<UserDto>[]>(
    () => [
      {
        id: 'edit',
        label: 'buttons.edit',
        onClick: openEditModal,
      },
      {
        id: 'deactivate',
        label: 'buttons.deactivate',
        tone: 'danger',
        hidden: (user) => user.status === 'Deactivated',
        onClick: (user) => setPendingAction({ user, kind: 'deactivate' }),
      },
      {
        id: 'activate',
        label: 'buttons.activate',
        hidden: (user) => user.status !== 'Deactivated',
        onClick: (user) => setPendingAction({ user, kind: 'activate' }),
      },
    ],
    [openEditModal],
  );

  const serverConfig = useMemo<DataTableServerConfig<UserDto>>(
    () => ({
      query: {
        page: table.page,
        limit: table.pageSize,
        sortBy: table.sortField,
        sortOrder: table.sortOrder,
        search: table.search,
        filters: table.filters,
      },
      onQueryChange: (next) => {
        table.setQuery({
          page: next.page ?? 1,
          pageSize: next.limit ?? 10,
          sortField: next.sortBy,
          sortOrder: next.sortOrder ?? 'asc',
          search: next.search ?? '',
          filters: next.filters ?? {},
        });
      },
      refreshKey,
      result: {
        data: table.data,
        total: table.total,
        loading: table.loading,
        error: table.error,
      },
    }),
    [refreshKey, table],
  );

  const confirmTitle =
    pendingAction?.kind === 'activate' ? 'Activate user' : 'Deactivate user';

  const confirmMessage = pendingAction
    ? pendingAction.kind === 'activate'
      ? `Activate "${pendingAction.user.name}" (${pendingAction.user.email}) so they can sign in again?`
      : `Deactivate "${pendingAction.user.name}" (${pendingAction.user.email})? They will no longer be able to sign in.`
    : '';

  return (
    <section className="space-y-6">
      <PageHeader
        title={t('navigation.userAndRoleManagement')}
        subtitle="Cross-zone directory for managing Enterprise admins, Zone admins, and End-user accounts."
        actions={
          <Link
            to="/enterprise/zones"
            className="inline-flex items-center rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] px-3.5 py-2 text-sm font-medium text-[var(--text-primary)] transition hover:bg-[var(--bg-card-hover)]"
          >
            {t('actions.manageZones')}
          </Link>
        }
      />

      <ChartCard
        title={t('pageTitles.userStatusByYear')}
        description={`Active accounts registered in ${statusYear} that remain active, and accounts deactivated in ${statusYear}. This shows yearly activity, not year-end totals.`}
        actions={
          <label className="flex items-center gap-2 text-sm font-medium text-[var(--text-secondary)]">
            {t('common.year')}
            <select
              aria-label="Select user status year"
              value={statusYear}
              onChange={(event) => setStatusYear(Number(event.target.value))}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 text-sm text-[var(--text-primary)] outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            >
              {Array.from({ length: Math.max(1, new Date().getFullYear() - 2021 + 1) }, (_, index) => 2022 + index)
                .reverse()
                .map((year) => <option key={year} value={year}>{year}</option>)}
            </select>
          </label>
        }
      >
        {statusCountsLoading ? (
          <p className="py-12 text-center text-sm text-[var(--text-secondary)]" role="status">{t('common.loadingUserStatus')}</p>
        ) : statusCountsError ? (
          <p className="py-12 text-center text-sm text-[var(--status-danger-text)]" role="alert">{statusCountsError}</p>
        ) : statusCounts.active + statusCounts.deactivated === 0 ? (
          <p className="py-12 text-center text-sm text-[var(--text-secondary)]">{t('common.noAccountActivityYear', { year: statusYear })}</p>
        ) : (
          <div className="grid items-center gap-4 md:grid-cols-[minmax(0,1fr)_auto]">
            <ChartWrapper height={240}>
              <PieChart>
                <Pie
                  data={[
                    { name: 'Active', value: statusCounts.active },
                    { name: 'Deactivated', value: statusCounts.deactivated },
                  ]}
                  dataKey="value"
                  nameKey="name"
                  innerRadius="58%"
                  outerRadius="82%"
                  paddingAngle={3}
                  stroke="none"
                >
                  <Cell fill="var(--status-success)" />
                  <Cell fill="var(--status-danger)" />
                </Pie>
                <Tooltip formatter={(value, name) => [
                  Number(value),
                  name === 'Active' ? 'Registered and still active' : 'Deactivated in selected year',
                ]} />
              </PieChart>
            </ChartWrapper>
            <ul className="flex flex-wrap gap-x-5 gap-y-2 text-sm md:flex-col">
              <li className="flex items-center gap-2 text-[var(--text-secondary)]">
                <span className="h-2.5 w-2.5 rounded-full bg-[var(--status-success)]" />
                {t('common.active')} <strong className="text-[var(--text-primary)]">{statusCounts.active}</strong>
              </li>
              <li className="flex items-center gap-2 text-[var(--text-secondary)]">
                <span className="h-2.5 w-2.5 rounded-full bg-[var(--status-danger)]" />
                Deactivated <strong className="text-[var(--text-primary)]">{statusCounts.deactivated}</strong>
              </li>
            </ul>
          </div>
        )}
      </ChartCard>

      <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] px-4 pt-2 shadow-[var(--shadow-sm)]">
        <Tabs
          id="enterprise-user-groups"
          ariaLabel="User groups"
          activeTabId={userGroup}
          onChange={(tabId) => {
            setUserGroup(tabId as UserGroupTab);
            table.setPage(1);
          }}
          tabs={([
            { id: 'all', label: 'All Users', panelId: 'enterprise-all-users-panel' },
            { id: 'zone-admins', label: 'Zone Admins', panelId: 'enterprise-admin-users-panel' },
            { id: 'consumers', label: 'Consumers', panelId: 'enterprise-consumer-users-panel' },
          ]).map((tab) => ({ ...tab, label: t(tab.label, { defaultValue: tab.label }) }))}
        />
        <div
          id={
            userGroup === 'all'
              ? 'enterprise-all-users-panel'
              : userGroup === 'zone-admins'
                ? 'enterprise-admin-users-panel'
                : 'enterprise-consumer-users-panel'
          }
          role="tabpanel"
          aria-labelledby={`enterprise-user-groups-tab-${userGroup}`}
          className="pt-4"
        >
          <DataTable<UserDto>
            columns={USER_COLUMNS}
            zoneColumn={ZONE_COLUMN}
            zoneFilter={zoneFilter}
            filters={[STATUS_FILTER]}
            searchPlaceholder={t('common.searchUsers')}
            getRowId={(user) => user.id}
            rowActions={rowActions}
            server={serverConfig}
            emptyTitle="No users found"
            emptyDescription="Try adjusting your zone, role, status filter, or search query."
          />
        </div>
      </div>

      <Modal
        isOpen={editingUser !== null}
        onClose={() => {
          if (!isSaving) closeEditModal();
        }}
        title={t('actions.editUser')}
        description={
          editingUser
            ? `Update account details for ${editingUser.name} (${editingUser.code}).`
            : undefined
        }
        size="md"
        footer={
          <>
            <button
              type="button"
              onClick={closeEditModal}
              disabled={isSaving}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-4 py-2 text-sm font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)] disabled:opacity-50"
            >
              {t('buttons.cancel')}
            </button>
            <button
              type="submit"
              form="enterprise-user-edit-form"
              disabled={isSaving}
              className="rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-white hover:bg-[var(--accent-hover)] disabled:cursor-not-allowed disabled:opacity-50"
            >
              {isSaving ? t('buttons.saving') : t('actions.saveChanges')}
            </button>
          </>
        }
      >
        <form
          id="enterprise-user-edit-form"
          onSubmit={handleEditSubmit}
          noValidate
          className="grid gap-4"
        >
          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            {t('table.headers.name')}
            <input
              required
              value={formValues.name}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, name: event.target.value }))
              }
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
            {fieldErrors.name ? (
              <span className="text-xs text-[var(--status-danger)]">{fieldErrors.name}</span>
            ) : null}
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            {t('table.headers.email')}
            <input
              type="email"
              required
              value={formValues.email}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, email: event.target.value }))
              }
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
            {fieldErrors.email ? (
              <span className="text-xs text-[var(--status-danger)]">{fieldErrors.email}</span>
            ) : null}
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            Phone (optional)
            <input
              value={formValues.phone}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, phone: event.target.value }))
              }
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
            {fieldErrors.phone ? (
              <span className="text-xs text-[var(--status-danger)]">{fieldErrors.phone}</span>
            ) : null}
          </label>

          {editingUser?.role !== 'EnterpriseAdmin' ? (
            <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
              {t('table.headers.zone')}
              <select
                value={formValues.zoneId}
                onChange={(event) =>
                  setFormValues((current) => ({ ...current, zoneId: event.target.value }))
                }
                className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
              >
                <option value="">{t('common.unassigned')}</option>
                {zones.map((zone) => (
                  <option key={zone.id} value={zone.id}>
                    {zone.name} ({zone.code})
                  </option>
                ))}
              </select>
              {fieldErrors.zoneId ? (
                <span className="text-xs text-[var(--status-danger)]">{fieldErrors.zoneId}</span>
              ) : null}
            </label>
          ) : null}
        </form>
      </Modal>

      <ConfirmDialog
        isOpen={pendingAction !== null}
        onClose={() => {
          if (!isActionLoading) setPendingAction(null);
        }}
        onConfirm={() => void handleConfirmAction()}
        title={confirmTitle}
        message={confirmMessage}
        confirmLabel={pendingAction?.kind === 'activate' ? t('buttons.activate') : t('buttons.deactivate')}
        tone={pendingAction?.kind === 'deactivate' ? 'danger' : 'default'}
        isLoading={isActionLoading}
      />
    </section>
  );
}
