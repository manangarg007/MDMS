import { useTranslation } from 'react-i18next';
import { useCallback, useEffect, useMemo, useState, type FormEvent } from 'react';
import {
  ConfirmDialog,
  DataTable,
  EmptyState,
  FormField,
  Input,
  Modal,
  PageHeader,
  StatusBadge,
  useToast,
} from '../../../shared/components';
import type {
  DataTableFilter,
  DataTableServerConfig,
} from '../../../shared/components';
import { importCustomerCsv, validateCustomerImport } from '../../../services/api/customersApi';
import { CsvImportDialog } from '../../../shared/components/CsvImportDialog';
import type { JsonServerTableQuery } from '../../../services/tableQuery';
import type {
  Meter,
  TableColumn,
  TableRowAction,
  User,
  UserStatus,
} from '../../../shared/types';
import { useAuth } from '../../auth/AuthContext';
import { useZoneDisplayName } from '../hooks/useZoneDisplayName';
import {
  createZoneCustomer,
  getZoneUserDetails,
  getZoneUsersPage,
  updateZoneUserStatus,
} from '../services';
import type { ZoneUserDetails, ZoneUsersQuery } from '../types';

const CUSTOMER_IMPORT_COLUMNS = ['name', 'email', 'phone'] as const;

type UserStatusFilter = UserStatus | '';

interface PendingStatusChange {
  user: User;
  nextStatus: UserStatus;
}

const USER_STATUS_FILTER: DataTableFilter<User> = {
  key: 'status',
  accessorKey: 'status',
  label: 'table.headers.status',
  options: [
    { label: 'Active', labelKey: 'common.active', value: 'active' },
    { label: 'Inactive', labelKey: 'common.inactive', value: 'deactivated' },
  ],
};

const USER_COLUMNS: TableColumn<User>[] = [
  {
    key: 'code',
    accessorKey: 'code',
    header: 'table.headers.customerId',
    sortable: true,
    render: (customer) => customer.code || 'Unavailable',
  },
  {
    key: 'name',
    accessorKey: 'name',
    header: 'table.headers.customer',
    sortable: true,
  },
  {
    key: 'email',
    accessorKey: 'email',
    header: 'table.headers.email',
    sortable: true,
  },
  {
    key: 'phone',
    accessorKey: 'phone',
    header: 'table.headers.phone',
    render: (user) => user.phone || '—',
  },
  {
    key: 'meterCount',
    header: 'table.headers.meterCount',
    sortable: true,
    align: 'right',
    sortValue: (user) => user.meterCount ?? user.assignedMeterIds?.length ?? 0,
    render: (user) => user.meterCount ?? user.assignedMeterIds?.length ?? 0,
  },
  {
    key: 'status',
    accessorKey: 'status',
    header: 'table.headers.status',
    sortable: true,
    render: (user) => (
      <StatusBadge
        status={user.status === 'deactivated' ? 'inactive' : user.status}
      />
    ),
  },
];

function getStatusFilter(query: JsonServerTableQuery): UserStatusFilter {
  const value = query.filters?.status;
  return value === 'active' || value === 'deactivated' ? value : '';
}

function formatCreatedAt(value?: string): string {
  if (!value) return 'Not available';
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? value : date.toLocaleDateString();
}

export default function ZoneUsersPage() {
  const { t } = useTranslation();
  const { user } = useAuth();
  const { showToast } = useToast();
  const zoneId = user?.zoneId ?? '';
  const zoneName = useZoneDisplayName(zoneId, user?.zoneName);
  const [isImportOpen, setIsImportOpen] = useState(false);
  const [isAddOpen, setIsAddOpen] = useState(false);
  const [newName, setNewName] = useState('');
  const [newEmail, setNewEmail] = useState('');
  const [newPhone, setNewPhone] = useState('');
  const [isCreating, setIsCreating] = useState(false);
  const [query, setQuery] = useState<JsonServerTableQuery>({
    page: 1,
    limit: 10,
    sortBy: 'name',
    sortOrder: 'asc',
    search: '',
    filters: { zoneId, role: 'end-user' },
  });
  const [tableRevision, setTableRevision] = useState(0);
  const [selectedUser, setSelectedUser] = useState<User | null>(null);
  const [userDetails, setUserDetails] = useState<ZoneUserDetails | null>(null);
  const [detailsLoading, setDetailsLoading] = useState(false);
  const [detailsError, setDetailsError] = useState<string | null>(null);
  const [pendingStatusChange, setPendingStatusChange] =
    useState<PendingStatusChange | null>(null);
  const [statusError, setStatusError] = useState<string | null>(null);
  const [isUpdatingStatus, setIsUpdatingStatus] = useState(false);

  const controlledQuery = useMemo<JsonServerTableQuery>(
    () => ({
      ...query,
      filters: { ...query.filters, zoneId, role: 'end-user' },
    }),
    [query, zoneId],
  );

  const handleQueryChange = useCallback((nextQuery: JsonServerTableQuery) => {
    setQuery({
      ...nextQuery,
      filters: { ...nextQuery.filters, zoneId, role: 'end-user' },
    });
  }, [zoneId]);

  const loadUsersPage = useCallback((
    tableQuery: JsonServerTableQuery,
    signal: AbortSignal,
  ) => {
    const request: ZoneUsersQuery = {
      zoneId,
      role: 'end-user',
      page: tableQuery.page,
      limit: tableQuery.limit,
      sortBy: tableQuery.sortBy,
      sortOrder: tableQuery.sortOrder,
      search: tableQuery.search,
      status: getStatusFilter(tableQuery) || undefined,
    };
    return getZoneUsersPage(request, signal);
  }, [zoneId]);

  const serverConfig = useMemo<DataTableServerConfig<User>>(
    () => ({
      loadPage: loadUsersPage,
      query: controlledQuery,
      onQueryChange: handleQueryChange,
      refreshKey: tableRevision,
    }),
    [controlledQuery, handleQueryChange, loadUsersPage, tableRevision],
  );

  const openDetails = useCallback((user: User) => {
    setSelectedUser(user);
    setUserDetails(null);
    setDetailsError(null);
    setStatusError(null);
  }, []);

  const closeDetails = useCallback(() => {
    setSelectedUser(null);
    setUserDetails(null);
    setDetailsError(null);
  }, []);

  const rowActions = useMemo<TableRowAction<User>[]>(() => [
    {
      id: 'details',
      label: 'buttons.viewDetails',
      onClick: openDetails,
    },
    {
      id: 'toggle-status',
      label: 'actions.changeStatus',
      onClick: (user) => {
        setStatusError(null);
        setPendingStatusChange({
          user,
          nextStatus: user.status === 'active' ? 'deactivated' : 'active',
        });
      },
    },
  ], [openDetails]);

  const selectedUserId = selectedUser?.id;

  useEffect(() => {
    if (!selectedUserId) return undefined;
    const userId = selectedUserId;

    const controller = new AbortController();
    let cancelled = false;

    async function loadDetails() {
      setDetailsLoading(true);
      setDetailsError(null);
      try {
        const result = await getZoneUserDetails(userId, controller.signal);
        if (!cancelled) setUserDetails(result);
      } catch (error: unknown) {
        if (cancelled || controller.signal.aborted) return;
        setDetailsError(
          error instanceof Error ? error.message : 'Unable to load customer details.',
        );
      } finally {
        if (!cancelled) setDetailsLoading(false);
      }
    }

    void loadDetails();

    return () => {
      cancelled = true;
      controller.abort();
    };
  }, [selectedUserId]);

  async function handleConfirmStatusChange() {
    if (!pendingStatusChange) return;
    setIsUpdatingStatus(true);
    setStatusError(null);

    try {
      const updatedUser = await updateZoneUserStatus(
        pendingStatusChange.user.id,
        pendingStatusChange.nextStatus,
      );
      setSelectedUser((current) => current?.id === updatedUser.id ? updatedUser : current);
      setUserDetails((current) => current?.user.id === updatedUser.id
        ? { ...current, user: updatedUser }
        : current);
      setPendingStatusChange(null);
      setTableRevision((revision) => revision + 1);
    } catch (error: unknown) {
      setStatusError(
        error instanceof Error ? error.message : 'Unable to update customer status.',
      );
    } finally {
      setIsUpdatingStatus(false);
    }
  }

  const pendingStatusLabel = pendingStatusChange?.nextStatus === 'active'
    ? 'activate'
    : 'deactivate';
  const meters: Meter[] = userDetails?.meters ?? [];

  async function copyMeterImportOwnerId(ownerId: string) {
    try {
      await navigator.clipboard.writeText(ownerId);
      showToast({ type: 'success', message: 'Meter import owner ID copied.' });
    } catch {
      showToast({ type: 'error', message: 'Unable to copy the meter import owner ID.' });
    }
  }

  async function handleAddCustomer(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!newName.trim() || !newEmail.trim()) return;
    setIsCreating(true);
    try {
      await createZoneCustomer({
        name: newName,
        email: newEmail,
        phone: newPhone,
      });
      showToast({
        type: 'success',
        message: t('messages.customerAdded'),
      });
      setNewName('');
      setNewEmail('');
      setNewPhone('');
      setIsAddOpen(false);
      setTableRevision((revision) => revision + 1);
    } catch (error: unknown) {
      showToast({
        type: 'error',
        message: error instanceof Error ? error.message : 'Unable to add customer.',
      });
    } finally {
      setIsCreating(false);
    }
  }

  return (
    <section className="space-y-6">
      <PageHeader
        title={t('pageTitles.zoneUserManagement')}
        subtitle={`Manage customers assigned to ${zoneName ?? 'your zone'}.`}
        actions={
          <div className="flex flex-wrap items-center gap-2">
            <button
              type="button"
              onClick={() => setIsImportOpen(true)}
              disabled={user?.role !== 'zone' || !zoneId}
              className="rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] px-4 py-2 text-sm font-semibold text-[var(--text-primary)] hover:bg-[var(--bg-card-hover)] disabled:opacity-50"
            >
              {t('buttons.importCsv')}
            </button>
            <button
              type="button"
              onClick={() => setIsAddOpen(true)}
              className="inline-flex items-center rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-white transition hover:bg-[var(--accent-hover)]"
            >
              + {t('actions.addCustomer')}
            </button>
          </div>
        }
      />

      {statusError && !pendingStatusChange ? (
        <p
          role="alert"
          className="rounded-lg border border-[var(--status-danger)] bg-[var(--status-danger-soft)] px-4 py-3 text-sm text-[var(--status-danger-text)]"
        >
          {statusError}
        </p>
      ) : null}

      <DataTable
        columns={USER_COLUMNS}
        filters={[USER_STATUS_FILTER]}
        getRowId={(user) => user.id}
        searchPlaceholder={t('common.searchCustomers')}
        initialPageSize={10}
        rowActions={rowActions}
        server={serverConfig}
      />

      {isImportOpen && (
        <CsvImportDialog
          title={t('csv.importCustomers')}
          templateFilename="customers-template.csv"
          description="Preview and validate customer rows for your zone. Name and email are required."
          columns={CUSTOMER_IMPORT_COLUMNS}
          validate={validateCustomerImport}
          importRows={importCustomerCsv}
          onRefresh={() => setTableRevision((revision) => revision + 1)}
          onClose={() => setIsImportOpen(false)}
        />
      )}

      <Modal
        isOpen={selectedUser !== null}
        onClose={closeDetails}
        title={t('pageTitles.customerDetails')}
        description={selectedUser?.name}
        size="lg"
        footer={selectedUser ? (
          <>
            <button
              type="button"
              onClick={closeDetails}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-4 py-2 text-sm font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)]"
            >
              {t('buttons.close')}
            </button>
            <button
              type="button"
              onClick={() => {
                setStatusError(null);
                setPendingStatusChange({
                  user: selectedUser,
                  nextStatus: selectedUser.status === 'active' ? 'deactivated' : 'active',
                });
              }}
              className="rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-white hover:bg-[var(--accent-hover)]"
            >
              {selectedUser.status === 'active' ? 'Deactivate customer' : 'Activate customer'}
            </button>
          </>
        ) : undefined}
      >
        {selectedUser ? (
          <div className="space-y-6">
            {detailsLoading ? (
              <p className="text-sm text-[var(--text-secondary)]" role="status">
                Loading customer details…
              </p>
            ) : null}

            {detailsError ? (
              <p
                role="alert"
                className="rounded-lg border border-[var(--status-danger)] bg-[var(--status-danger-soft)] px-4 py-3 text-sm text-[var(--status-danger-text)]"
              >
                {detailsError}
              </p>
            ) : null}

            <dl className="grid gap-4 sm:grid-cols-2">
              <div>
                <dt className="text-xs font-semibold uppercase tracking-wide text-[var(--text-muted)]">{t('table.headers.name')}</dt>
                <dd className="mt-1 text-sm font-medium text-[var(--text-primary)]">{selectedUser.name}</dd>
              </div>
              <div>
                <dt className="text-xs font-semibold uppercase tracking-wide text-[var(--text-muted)]">{t('table.headers.customerId')}</dt>
                <dd className="mt-1 text-sm text-[var(--text-primary)]">
                  {selectedUser.code || 'Unavailable'}
                  <button
                    type="button"
                    onClick={() => void copyMeterImportOwnerId(selectedUser.id)}
                    className="mt-1 block text-xs font-medium text-[var(--accent-text)] hover:underline"
                  >
                    {t('actions.copyOwnerId')}
                  </button>
                </dd>
              </div>
              <div>
                <dt className="text-xs font-semibold uppercase tracking-wide text-[var(--text-muted)]">{t('table.headers.email')}</dt>
                <dd className="mt-1 break-all text-sm text-[var(--text-primary)]">{selectedUser.email}</dd>
              </div>
              <div>
                <dt className="text-xs font-semibold uppercase tracking-wide text-[var(--text-muted)]">{t('table.headers.phone')}</dt>
                <dd className="mt-1 text-sm text-[var(--text-primary)]">{selectedUser.phone || 'Not provided'}</dd>
              </div>
              <div>
                <dt className="text-xs font-semibold uppercase tracking-wide text-[var(--text-muted)]">{t('table.headers.zone')}</dt>
                <dd className="mt-1 text-sm text-[var(--text-primary)]">{selectedUser.zoneName?.trim() || zoneName || 'Your zone'}</dd>
              </div>
              <div>
                <dt className="text-xs font-semibold uppercase tracking-wide text-[var(--text-muted)]">{t('table.headers.status')}</dt>
                <dd className="mt-1">
                  <StatusBadge status={selectedUser.status === 'deactivated' ? 'inactive' : selectedUser.status} />
                </dd>
              </div>
              <div>
                <dt className="text-xs font-semibold uppercase tracking-wide text-[var(--text-muted)]">{t('common.customerSince')}</dt>
                <dd className="mt-1 text-sm text-[var(--text-primary)]">{formatCreatedAt(selectedUser.createdAt)}</dd>
              </div>
            </dl>

            <div className="space-y-3">
              <div className="flex items-center justify-between gap-3">
                <h3 className="text-sm font-semibold text-[var(--text-primary)]">{t('pageTitles.assignedMeters')}</h3>
                <span className="text-xs text-[var(--text-secondary)]">
                  {detailsLoading ? 'Loading…' : `${meters.length} ${meters.length === 1 ? 'meter' : 'meters'}`}
                </span>
              </div>
              {detailsLoading || detailsError ? null : meters.length === 0 ? (
                <EmptyState
                  title={t('messages.noAssignedMeters')}
                  description="This customer does not have any meters assigned in the current data."
                  className="min-h-36 border-0 bg-[var(--bg-subtle)]"
                />
              ) : (
                <ul className="divide-y divide-[var(--border-subtle)] rounded-lg border border-[var(--border-subtle)]">
                  {meters.map((meter) => (
                    <li key={meter.id} className="flex flex-wrap items-center justify-between gap-3 px-4 py-3">
                      <div>
                        <p className="text-sm font-medium text-[var(--text-primary)]">{meter.meterNumber}</p>
                        <p className="mt-0.5 text-xs text-[var(--text-secondary)]">
                          {meter.tariffCategory} tariff · {meter.address || 'Address unavailable'}
                        </p>
                      </div>
                      <StatusBadge status={meter.status === 'deactivated' ? 'inactive' : meter.status} />
                    </li>
                  ))}
                </ul>
              )}
            </div>
          </div>
        ) : null}
      </Modal>

      <ConfirmDialog
        isOpen={pendingStatusChange !== null}
        onClose={() => {
          if (!isUpdatingStatus) {
            setPendingStatusChange(null);
            setStatusError(null);
          }
        }}
        onConfirm={() => void handleConfirmStatusChange()}
        title={`${pendingStatusLabel === 'activate' ? 'Activate' : 'Deactivate'} customer?`}
        message={pendingStatusChange
          ? statusError
            ? `${statusError} Try again to ${pendingStatusLabel} ${pendingStatusChange.user.name}.`
            : `Are you sure you want to ${pendingStatusLabel} ${pendingStatusChange.user.name}?`
          : ''}
        confirmLabel={pendingStatusLabel === 'activate' ? t('buttons.activate') : t('buttons.deactivate')}
        tone={pendingStatusLabel === 'deactivate' ? 'danger' : 'default'}
        isLoading={isUpdatingStatus}
      />

      <Modal
        isOpen={isAddOpen}
        onClose={() => {
          if (!isCreating) setIsAddOpen(false);
        }}
        title={t('actions.addCustomer')}
        description={`Create a new customer in ${zoneName ?? 'your zone'} and send their login credentials email.`}
        size="md"
        footer={(
          <>
            <button
              type="button"
              onClick={() => setIsAddOpen(false)}
              disabled={isCreating}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-4 py-2 text-sm font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)] disabled:opacity-50"
            >
              {t('buttons.cancel')}
            </button>
            <button
              type="submit"
              form="zone-add-customer-form"
              disabled={isCreating}
              className="rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-white hover:bg-[var(--accent-hover)] disabled:opacity-50"
            >
              {isCreating ? 'Creating…' : 'Create Customer'}
            </button>
          </>
        )}
      >
        <form
          id="zone-add-customer-form"
          onSubmit={(event) => void handleAddCustomer(event)}
          className="space-y-4"
        >
          <FormField id="zone-customer-name" label="Full name" required>
            <Input
              id="zone-customer-name"
              required
              value={newName}
              onChange={(event) => setNewName(event.target.value)}
              placeholder="e.g. Ananya Shetty"
            />
          </FormField>
          <FormField id="zone-customer-email" label="Email address" required>
            <Input
              id="zone-customer-email"
              type="email"
              required
              value={newEmail}
              onChange={(event) => setNewEmail(event.target.value)}
              placeholder="e.g. ananya@mdms.in"
            />
          </FormField>
          <FormField id="zone-customer-phone" label="Phone number">
            <Input
              id="zone-customer-phone"
              type="tel"
              value={newPhone}
              onChange={(event) => setNewPhone(event.target.value)}
              placeholder="+919845010001"
            />
          </FormField>
        </form>
      </Modal>
    </section>
  );
}
