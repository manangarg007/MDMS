import axios from 'axios';
import { useCallback, useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { Cell, Pie, PieChart, Tooltip } from 'recharts';
import {
  ChartCard,
  ChartWrapper,
  DataTable,
  PageHeader,
  StatusBadge,
  Tabs,
} from '../../../shared/components';
import type { DataTableFilter, DataTableServerConfig } from '../../../shared/components';
import type { JsonServerTableQuery } from '../../../services/tableQuery';
import type {
  TableColumn,
  TableRowAction,
  User,
  UserRole,
  UserStatus,
  Zone,
} from '../../../shared/types';
import {
  getEnterpriseUserStatusCounts,
  getEnterpriseUsersPage,
  getEnterpriseZonesPage,
} from '../services';

const ROLE_LABELS: Record<UserRole, string> = {
  enterprise: 'Enterprise',
  zone: 'Zone Admin',
  'end-user': 'End-user',
};

const STATUS_FILTER: DataTableFilter<User> = {
  key: 'status',
  accessorKey: 'status',
  label: 'Status',
  options: [
    { label: 'Active', value: 'active' },
    { label: 'Inactive', value: 'deactivated' },
  ],
};

function isUserStatus(value: string): value is UserStatus {
  return value === 'active' || value === 'deactivated';
}

function getStringFilter(query: JsonServerTableQuery, key: string): string | undefined {
  const value = query.filters?.[key];
  return typeof value === 'string' && value.trim().length > 0 ? value.trim() : undefined;
}

const USER_COLUMNS: TableColumn<User>[] = [
  {
    key: 'id',
    accessorKey: 'id',
    header: 'User ID',
    sortable: true,
    render: (user) => user.code ?? user.id,
  },
  { key: 'name', accessorKey: 'name', header: 'Name', sortable: true },
  { key: 'email', accessorKey: 'email', header: 'Email', sortable: true },
  {
    key: 'phone',
    accessorKey: 'phone',
    header: 'Phone',
    sortable: true,
    render: (user) => user.phone ?? '—',
  },
  {
    key: 'role',
    accessorKey: 'role',
    header: 'Role',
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
    header: 'Status',
    sortable: true,
    render: (user) => (
      <StatusBadge status={user.status === 'deactivated' ? 'inactive' : user.status} />
    ),
  },
];

const ZONE_COLUMN: TableColumn<User> = {
  key: 'zoneName',
  accessorKey: 'zoneName',
  header: 'Zone',
  sortable: true,
  render: (user) => user.zoneName ?? user.zoneId ?? 'Organization-wide',
};

export default function EnterpriseUsersPage() {
  const [userGroup, setUserGroup] = useState<'admins' | 'consumers'>('admins');
  const [statusYear, setStatusYear] = useState(new Date().getFullYear());
  const [statusCounts, setStatusCounts] = useState({ active: 0, deactivated: 0 });
  const [statusCountsLoading, setStatusCountsLoading] = useState(true);
  const [statusCountsError, setStatusCountsError] = useState<string | null>(null);
  const [zones, setZones] = useState<Zone[]>([]);
  const [query, setQuery] = useState<JsonServerTableQuery>({
    page: 1,
    limit: 10,
    sortBy: 'id',
    sortOrder: 'asc',
  });
  const refreshKey = 0;

  useEffect(() => {
    const controller = new AbortController();
    let cancelled = false;

    async function loadZones() {
      try {
        const result = await getEnterpriseZonesPage(
          { page: 1, limit: 100, sortBy: 'name', sortOrder: 'asc' },
          controller.signal,
        );
        if (!cancelled) {
          setZones(result.data);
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

  const zoneFilter = useMemo<DataTableFilter<User>>(
    () => ({
      key: 'zoneId',
      accessorKey: 'zoneId',
      label: 'Zone',
      placeholder: 'All zones',
      options: zones.map((zone) => ({
        label: zone.name,
        value: zone.id,
      })),
    }),
    [zones],
  );

  const loadUsers = useCallback(
    (tableQuery: JsonServerTableQuery, signal: AbortSignal) => {
      const rawStatus = getStringFilter(tableQuery, 'status');

      return getEnterpriseUsersPage(
        {
          page: tableQuery.page,
          limit: tableQuery.limit,
          sortBy: tableQuery.sortBy,
          sortOrder: tableQuery.sortOrder,
          search: tableQuery.search,
          zoneId: getStringFilter(tableQuery, 'zoneId'),
          roleGroup: userGroup,
          status: rawStatus && isUserStatus(rawStatus) ? rawStatus : undefined,
        },
        signal,
      );
    },
    [userGroup],
  );

  const serverConfig = useMemo<DataTableServerConfig<User>>(
    () => ({
      loadPage: loadUsers,
      query,
      onQueryChange: setQuery,
      refreshKey,
    }),
    [loadUsers, query, refreshKey],
  );

  const rowActions = useMemo<TableRowAction<User>[]>(
    () => [],
    [],
  );

  return (
    <section className="space-y-6">
      <PageHeader
        title="User & Role Management"
        subtitle="Cross-zone directory for managing Enterprise admins, Zone admins, and End-user accounts."
        actions={
          <Link
            to="/enterprise/zones"
            className="inline-flex items-center rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] px-3.5 py-2 text-sm font-medium text-[var(--text-primary)] transition hover:bg-[var(--bg-card-hover)]"
          >
            Manage Zones
          </Link>
        }
      />

      <ChartCard
        title="User Status by Year"
        description={`Active accounts registered and accounts deactivated in ${statusYear}.`}
        actions={
          <label className="flex items-center gap-2 text-sm font-medium text-[var(--text-secondary)]">
            Year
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
          <p className="py-12 text-center text-sm text-[var(--text-secondary)]" role="status">Loading user status…</p>
        ) : statusCountsError ? (
          <p className="py-12 text-center text-sm text-[var(--status-danger-text)]" role="alert">{statusCountsError}</p>
        ) : statusCounts.active + statusCounts.deactivated === 0 ? (
          <p className="py-12 text-center text-sm text-[var(--text-secondary)]">No users were created in {statusYear}.</p>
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
                <Tooltip formatter={(value) => [Number(value), 'Users']} />
              </PieChart>
            </ChartWrapper>
            <ul className="flex flex-wrap gap-x-5 gap-y-2 text-sm md:flex-col">
              <li className="flex items-center gap-2 text-[var(--text-secondary)]">
                <span className="h-2.5 w-2.5 rounded-full bg-[var(--status-success)]" />
                Active <strong className="text-[var(--text-primary)]">{statusCounts.active}</strong>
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
            const nextGroup = tabId as 'admins' | 'consumers';
            setUserGroup(nextGroup);
            setQuery((current) => ({ ...current, page: 1 }));
          }}
          tabs={[
            { id: 'admins', label: 'Admins', panelId: 'enterprise-admin-users-panel' },
            { id: 'consumers', label: 'Consumers', panelId: 'enterprise-consumer-users-panel' },
          ]}
        />
        <div
          id={userGroup === 'admins' ? 'enterprise-admin-users-panel' : 'enterprise-consumer-users-panel'}
          role="tabpanel"
          aria-labelledby={`enterprise-user-groups-tab-${userGroup}`}
          className="pt-4"
        >
      <DataTable<User>
        columns={USER_COLUMNS}
        zoneColumn={ZONE_COLUMN}
        zoneFilter={zoneFilter}
        filters={[STATUS_FILTER]}
        searchPlaceholder="Search users by ID, name, email, phone, or zone..."
        getRowId={(user) => user.id}
        rowActions={rowActions}
        server={serverConfig}
        emptyTitle="No users found"
        emptyDescription="Try adjusting your zone, role, status filter, or search query."
      />
        </div>
      </div>

    </section>
  );
}
