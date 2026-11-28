import axios from 'axios';
import { useCallback, useEffect, useMemo, useState } from 'react';
import type { FormEvent } from 'react';
import { Link } from 'react-router-dom';
import {
  ConfirmDialog,
  DataTable,
  Modal,
  PageHeader,
  StatusBadge,
  useToast,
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
  getEnterpriseUsersPage,
  getEnterpriseZonesPage,
  updateEnterpriseUser,
  updateEnterpriseUserStatus,
} from '../services';
import type { UpdateEnterpriseUserInput } from '../types';

interface UserFormValues {
  name: string;
  email: string;
  phone: string;
  role: UserRole;
  zoneId: string;
  status: UserStatus;
}

type PendingUserConfirm =
  | {
      kind: 'status';
      user: User;
      nextStatus: UserStatus;
    }
  | {
      kind: 'save';
      user: User;
      payload: UpdateEnterpriseUserInput;
    };

const EMPTY_USER_FORM: UserFormValues = {
  name: '',
  email: '',
  phone: '',
  role: 'end-user',
  zoneId: '',
  status: 'active',
};

const ROLE_LABELS: Record<UserRole, string> = {
  enterprise: 'Enterprise',
  zone: 'Zone Admin',
  'end-user': 'End-user',
};

const ROLE_FILTER: DataTableFilter<User> = {
  key: 'role',
  accessorKey: 'role',
  label: 'Role',
  options: [
    { label: 'Enterprise', value: 'enterprise' },
    { label: 'Zone Admin', value: 'zone' },
    { label: 'End-user', value: 'end-user' },
  ],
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

function isUserRole(value: string): value is UserRole {
  return value === 'enterprise' || value === 'zone' || value === 'end-user';
}

function isUserStatus(value: string): value is UserStatus {
  return value === 'active' || value === 'deactivated';
}

function getStringFilter(query: JsonServerTableQuery, key: string): string | undefined {
  const value = query.filters?.[key];
  return typeof value === 'string' && value.trim().length > 0 ? value.trim() : undefined;
}

function createFormValues(user: User): UserFormValues {
  return {
    name: user.name,
    email: user.email,
    phone: user.phone ?? '',
    role: user.role,
    zoneId: user.zoneId ?? '',
    status: user.status,
  };
}

const USER_COLUMNS: TableColumn<User>[] = [
  { key: 'id', accessorKey: 'id', header: 'User ID', sortable: true },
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
  const { showToast } = useToast();

  const [zones, setZones] = useState<Zone[]>([]);
  const [query, setQuery] = useState<JsonServerTableQuery>({
    page: 1,
    limit: 10,
    sortBy: 'id',
    sortOrder: 'asc',
  });
  const [refreshKey, setRefreshKey] = useState(0);

  const [editingUser, setEditingUser] = useState<User | null>(null);
  const [formValues, setFormValues] = useState<UserFormValues>(EMPTY_USER_FORM);
  const [isSaving, setIsSaving] = useState(false);

  const [pendingConfirm, setPendingConfirm] = useState<PendingUserConfirm | null>(null);
  const [isConfirmLoading, setIsConfirmLoading] = useState(false);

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

  const zoneFilter = useMemo<DataTableFilter<User>>(
    () => ({
      key: 'zoneId',
      accessorKey: 'zoneId',
      label: 'Zone',
      placeholder: 'All zones',
      options: zones.map((zone) => ({
        label: `${zone.name} (${zone.id})`,
        value: zone.id,
      })),
    }),
    [zones],
  );

  const loadUsers = useCallback(
    (tableQuery: JsonServerTableQuery, signal: AbortSignal) => {
      const rawRole = getStringFilter(tableQuery, 'role');
      const rawStatus = getStringFilter(tableQuery, 'status');

      return getEnterpriseUsersPage(
        {
          page: tableQuery.page,
          limit: tableQuery.limit,
          sortBy: tableQuery.sortBy,
          sortOrder: tableQuery.sortOrder,
          search: tableQuery.search,
          zoneId: getStringFilter(tableQuery, 'zoneId'),
          role: rawRole && isUserRole(rawRole) ? rawRole : undefined,
          status: rawStatus && isUserStatus(rawStatus) ? rawStatus : undefined,
        },
        signal,
      );
    },
    [],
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

  const openEditModal = useCallback((user: User) => {
    setEditingUser(user);
    setFormValues(createFormValues(user));
  }, []);

  const closeEditModal = useCallback(() => {
    if (!isSaving) {
      setEditingUser(null);
    }
  }, [isSaving]);

  const rowActions = useMemo<TableRowAction<User>[]>(
    () => [
      {
        id: 'edit',
        label: 'Edit User & Role',
        onClick: openEditModal,
      },
      {
        id: 'activate',
        label: 'Activate',
        hidden: (user) => user.status === 'active',
        onClick: (user) =>
          setPendingConfirm({ kind: 'status', user, nextStatus: 'active' }),
      },
      {
        id: 'deactivate',
        label: 'Deactivate',
        variant: 'danger',
        hidden: (user) => user.status === 'deactivated',
        onClick: (user) =>
          setPendingConfirm({ kind: 'status', user, nextStatus: 'deactivated' }),
      },
    ],
    [openEditModal],
  );

  async function commitUserUpdate(user: User, payload: UpdateEnterpriseUserInput) {
    setIsSaving(true);
    try {
      await updateEnterpriseUser(user.id, payload);
      showToast({
        type: 'success',
        message: `Updated ${payload.name ?? user.name} (${user.id}).`,
      });
      setEditingUser(null);
      setPendingConfirm(null);
      setRefreshKey((current) => current + 1);
    } catch (err: unknown) {
      const message = err instanceof Error ? err.message : 'Unable to update user.';
      showToast({ type: 'error', message });
    } finally {
      setIsSaving(false);
    }
  }

  function handleFormSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!editingUser) return;

    const matchedZone = zones.find((zone) => zone.id === formValues.zoneId);
    const trimmedZoneId = formValues.zoneId.trim();
    const payload: UpdateEnterpriseUserInput = {
      name: formValues.name.trim(),
      email: formValues.email.trim(),
      phone: formValues.phone.trim() || undefined,
      role: formValues.role,
      status: formValues.status,
      zoneId: trimmedZoneId || undefined,
      zoneName: trimmedZoneId ? (matchedZone?.name ?? editingUser.zoneName) : undefined,
    };

    const roleOrStatusChanged =
      formValues.role !== editingUser.role || formValues.status !== editingUser.status;

    if (roleOrStatusChanged) {
      setPendingConfirm({ kind: 'save', user: editingUser, payload });
      return;
    }

    void commitUserUpdate(editingUser, payload);
  }

  async function handleConfirmAction() {
    if (!pendingConfirm) return;
    setIsConfirmLoading(true);

    try {
      if (pendingConfirm.kind === 'status') {
        const { user, nextStatus } = pendingConfirm;
        await updateEnterpriseUserStatus(user.id, nextStatus);
        showToast({
          type: 'success',
          message: `User ${user.name} is now ${nextStatus === 'deactivated' ? 'inactive' : 'active'}.`,
        });
        setPendingConfirm(null);
        setRefreshKey((current) => current + 1);
      } else {
        await commitUserUpdate(pendingConfirm.user, pendingConfirm.payload);
      }
    } catch (err: unknown) {
      const message = err instanceof Error ? err.message : 'Unable to update user.';
      showToast({ type: 'error', message });
    } finally {
      setIsConfirmLoading(false);
    }
  }

  const confirmTitle =
    pendingConfirm?.kind === 'status'
      ? pendingConfirm.nextStatus === 'active'
        ? 'Activate user'
        : 'Deactivate user'
      : 'Confirm role & status update';

  const confirmMessage = pendingConfirm
    ? pendingConfirm.kind === 'status'
      ? `Change status of ${pendingConfirm.user.name} (${pendingConfirm.user.id}) to "${pendingConfirm.nextStatus === 'deactivated' ? 'inactive' : 'active'}"?`
      : `Apply role/status changes to ${pendingConfirm.user.name} (${pendingConfirm.user.id})? Role: ${ROLE_LABELS[pendingConfirm.payload.role ?? pendingConfirm.user.role]}, Status: ${(pendingConfirm.payload.status ?? pendingConfirm.user.status) === 'deactivated' ? 'inactive' : 'active'}.`
    : '';

  const isDangerConfirm =
    pendingConfirm?.kind === 'status' && pendingConfirm.nextStatus === 'deactivated';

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

      <DataTable<User>
        columns={USER_COLUMNS}
        zoneColumn={ZONE_COLUMN}
        zoneFilter={zoneFilter}
        filters={[ROLE_FILTER, STATUS_FILTER]}
        searchPlaceholder="Search users by ID, name, email, phone, or zone..."
        getRowId={(user) => user.id}
        rowActions={rowActions}
        server={serverConfig}
        emptyTitle="No users found"
        emptyDescription="Try adjusting your zone, role, status filter, or search query."
      />

      <Modal
        isOpen={editingUser !== null}
        onClose={closeEditModal}
        title={editingUser ? `Edit ${editingUser.name}` : 'Edit User'}
        description={editingUser ? `User ID ${editingUser.id}` : undefined}
        size="lg"
        footer={
          <>
            <button
              type="button"
              onClick={closeEditModal}
              disabled={isSaving}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-4 py-2 text-sm font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)] disabled:opacity-50"
            >
              Cancel
            </button>
            <button
              type="submit"
              form="enterprise-user-form"
              disabled={isSaving}
              className="rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-white hover:bg-[var(--accent-hover)] disabled:cursor-not-allowed disabled:opacity-50"
            >
              {isSaving ? 'Saving…' : 'Save Changes'}
            </button>
          </>
        }
      >
        <form
          id="enterprise-user-form"
          onSubmit={handleFormSubmit}
          className="grid gap-4 sm:grid-cols-2"
        >
          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            Full Name
            <input
              required
              value={formValues.name}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, name: event.target.value }))
              }
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            Email
            <input
              required
              type="email"
              value={formValues.email}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, email: event.target.value }))
              }
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            Phone
            <input
              value={formValues.phone}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, phone: event.target.value }))
              }
              placeholder="+91..."
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            Role
            <select
              value={formValues.role}
              onChange={(event) => {
                const nextRole = event.target.value;
                if (isUserRole(nextRole)) {
                  setFormValues((current) => ({
                    ...current,
                    role: nextRole,
                    zoneId: nextRole === 'enterprise' ? '' : current.zoneId,
                  }));
                }
              }}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            >
              <option value="enterprise">Enterprise</option>
              <option value="zone">Zone Admin</option>
              <option value="end-user">End-user</option>
            </select>
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            Assigned Zone
            <select
              value={formValues.zoneId}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, zoneId: event.target.value }))
              }
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            >
              <option value="">Organization-wide (No zone)</option>
              {zones.map((zone) => (
                <option key={zone.id} value={zone.id}>
                  {zone.name} ({zone.id})
                </option>
              ))}
            </select>
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            Status
            <select
              value={formValues.status}
              onChange={(event) => {
                const nextStatus = event.target.value;
                if (isUserStatus(nextStatus)) {
                  setFormValues((current) => ({ ...current, status: nextStatus }));
                }
              }}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            >
              <option value="active">Active</option>
              <option value="deactivated">Inactive</option>
            </select>
          </label>
        </form>
      </Modal>

      <ConfirmDialog
        isOpen={pendingConfirm !== null}
        onClose={() => {
          if (!isConfirmLoading) setPendingConfirm(null);
        }}
        onConfirm={() => void handleConfirmAction()}
        title={confirmTitle}
        message={confirmMessage}
        confirmLabel={
          pendingConfirm?.kind === 'status'
            ? pendingConfirm.nextStatus === 'active'
              ? 'Activate'
              : 'Deactivate'
            : 'Confirm Update'
        }
        tone={isDangerConfirm ? 'danger' : 'default'}
        isLoading={isConfirmLoading}
      />
    </section>
  );
}
