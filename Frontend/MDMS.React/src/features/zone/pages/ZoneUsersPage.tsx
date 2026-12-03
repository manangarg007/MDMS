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
} from '../../../shared/components';
import type { DataTableServerConfig } from '../../../shared/components';
import type { TableColumn, TableRowAction } from '../../../shared/types';
import type { JsonServerTableQuery } from '../../../services/tableQuery';
import { useAuth } from '../../auth/AuthContext';
import { useServerTable } from '../../../shared/hooks/useServerTable';
import { useFormSubmit } from '../../../shared/hooks/useFormSubmit';
import {
  createCustomer,
  setCustomerStatus,
  updateCustomer,
} from '../../../services/api/customersApi';
import type { CreateCustomerRequest, CustomerDto, UpdateCustomerRequest } from '../../../services/api/contracts';
import { required, isEmail } from '../../../shared/utils/validators';

type CustomerStatus = 'Active' | 'Deactivated';

interface PendingStatusChange {
  user: CustomerDto;
  nextStatus: CustomerStatus;
}

const USER_STATUS_FILTER_OPTIONS = [
  { label: 'All', value: '' },
  { label: 'Active', value: 'Active' },
  { label: 'Inactive', value: 'Deactivated' },
];

const USER_COLUMNS: TableColumn<CustomerDto>[] = [
  {
    key: 'id',
    accessorKey: 'code',
    header: 'Customer ID',
    sortable: true,
    render: (customer) => customer.code || customer.id,
  },
  {
    key: 'name',
    accessorKey: 'name',
    header: 'Customer',
    sortable: true,
  },
  {
    key: 'email',
    accessorKey: 'email',
    header: 'Email',
    sortable: true,
  },
  {
    key: 'phone',
    accessorKey: 'phone',
    header: 'Phone',
    sortable: true,
    render: (customer) => customer.phone || '—',
  },
  {
    key: 'meterCount',
    header: 'Meters',
    sortable: true,
    align: 'right',
    sortValue: (customer) => customer.meterCount,
    render: (customer) => customer.meterCount,
  },
  {
    key: 'status',
    accessorKey: 'status',
    header: 'Status',
    sortable: true,
    render: (customer) => (
      <StatusBadge
        status={customer.status === 'Deactivated' ? 'inactive' : 'active'}
      />
    ),
  },
];

function formatCreatedAt(value?: string): string {
  if (!value) return 'Not available';
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? value : date.toLocaleDateString();
}

function toApiStatus(status: 'active' | 'deactivated'): CustomerStatus {
  return status === 'deactivated' ? 'Deactivated' : 'Active';
}

export default function ZoneUsersPage() {
  const { user } = useAuth();
  const zoneId = user?.zoneId ?? '';

  // --- Form state ---
  const [isAddOpen, setIsAddOpen] = useState(false);
  const [addName, setAddName] = useState('');
  const [addEmail, setAddEmail] = useState('');
  const [addPhone, setAddPhone] = useState('');
  const [addNameError, setAddNameError] = useState<string | undefined>();
  const [addEmailError, setAddEmailError] = useState<string | undefined>();

  const [isEditOpen, setIsEditOpen] = useState(false);
  const [editCustomer, setEditCustomer] = useState<CustomerDto | null>(null);
  const [editName, setEditName] = useState('');
  const [editEmail, setEditEmail] = useState('');
  const [editPhone, setEditPhone] = useState('');
  const [editNameError, setEditNameError] = useState<string | undefined>();
  const [editEmailError, setEditEmailError] = useState<string | undefined>();

  // --- Status change state ---
  const [pendingStatusChange, setPendingStatusChange] =
    useState<PendingStatusChange | null>(null);
  const [statusError, setStatusError] = useState<string | null>(null);

  // --- Details view state (meters still from json-server; out of scope) ---
  const [selectedUser, setSelectedUser] = useState<CustomerDto | null>(null);
  const [userDetails, setUserDetails] = useState<{ meters: import('../../../shared/types').Meter[] } | null>(null);
  const [detailsLoading, setDetailsLoading] = useState(false);
  const [detailsError, setDetailsError] = useState<string | null>(null);

  // --- Customer list via shared table hook (ASP.NET API) ---
  const table = useServerTable<CustomerDto>('/api/customers', {
    apiMode: true,
    pageSize: 10,
    sortField: 'name',
    sortOrder: 'asc',
    filters: { zoneId, role: 'end-user' },
  });

  const query = useMemo<JsonServerTableQuery>(() => ({
    page: table.page,
    limit: table.pageSize,
    sortBy: table.sortField,
    sortOrder: table.sortOrder,
    search: table.search,
    filters: table.filters,
  }), [table]);

  const handleQueryChange = useCallback((nextQuery: JsonServerTableQuery) => {
    table.setQuery({
      page: nextQuery.page,
      pageSize: nextQuery.limit,
      sortField: nextQuery.sortBy,
      sortOrder: nextQuery.sortOrder,
      search: nextQuery.search,
      filters: nextQuery.filters,
    });
  }, [table]);

  const serverConfig = useMemo<DataTableServerConfig<CustomerDto>>(() => ({
    query,
    onQueryChange: handleQueryChange,
    result: {
      data: table.data,
      total: table.total,
      loading: table.loading,
      error: table.error,
    },
  }), [query, handleQueryChange, table.data, table.total, table.loading, table.error]);

  const refreshTable = useCallback(() => {
    table.setPage(table.page);
  }, [table]);

  // --- Add customer form submit ---
  const { isSaving: isCreating, submit: submitAdd } = useFormSubmit(
    async () => {
      const request: CreateCustomerRequest = {
        name: addName.trim(),
        email: addEmail.trim(),
        phone: addPhone.trim() || undefined,
      };
      await createCustomer(request);
    },
    {
      successMessage: 'Customer added and credentials email sent.',
      errorMessage: 'Unable to add customer.',
    },
  );

  function handleAddSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const nameError = required(addName, 'Full name');
    const emailError = required(addEmail, 'Email address') ?? isEmail(addEmail);
    setAddNameError(nameError);
    setAddEmailError(emailError);
    if (nameError || emailError) return;
    void submitAdd();
  }

  // --- Edit customer form submit ---
  const { isSaving: isUpdating, submit: submitUpdate } = useFormSubmit(
    async () => {
      if (!editCustomer) return;
      const request: UpdateCustomerRequest = {
        name: editName.trim(),
        email: editEmail.trim(),
        phone: editPhone.trim() || undefined,
      };
      await updateCustomer(editCustomer.id, request);
      setIsEditOpen(false);
      setEditCustomer(null);
      refreshTable();
    },
    {
      successMessage: 'Customer updated.',
      errorMessage: 'Unable to update customer.',
    },
  );

  function openEdit(customer: CustomerDto) {
    setEditCustomer(customer);
    setEditName(customer.name);
    setEditEmail(customer.email);
    setEditPhone(customer.phone ?? '');
    setEditNameError(undefined);
    setEditEmailError(undefined);
    setIsEditOpen(true);
  }

  function handleUpdateSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const nameError = required(editName, 'Full name');
    const emailError = required(editEmail, 'Email address') ?? isEmail(editEmail);
    setEditNameError(nameError);
    setEditEmailError(emailError);
    if (nameError || emailError) return;
    void submitUpdate();
  }

  // --- Status change submit ---
  const { isSaving: isStatusSaving, submit: submitStatusChange } = useFormSubmit(
    async () => {
      if (!pendingStatusChange) return;
      await setCustomerStatus(
        pendingStatusChange.user.id,
        toApiStatus(pendingStatusChange.nextStatus === 'Deactivated' ? 'active' : 'deactivated'),
      );
      setPendingStatusChange(null);
      refreshTable();
    },
    {
      successMessage: 'Customer status updated.',
      errorMessage: 'Unable to update customer status.',
    },
  );

  async function handleConfirmStatusChange() {
    if (!pendingStatusChange) return;
    setStatusError(null);
    void submitStatusChange();
  }

  const openDetails = useCallback((customer: CustomerDto) => {
    setSelectedUser(customer);
    setUserDetails(null);
    setDetailsError(null);
    setStatusError(null);
  }, []);

  const closeDetails = useCallback(() => {
    setSelectedUser(null);
    setUserDetails(null);
    setDetailsError(null);
  }, []);

  const rowActions = useMemo<TableRowAction<CustomerDto>[]>(() => [
    {
      id: 'details',
      label: 'View details',
      onClick: openDetails,
    },
    {
      id: 'edit',
      label: 'Edit customer',
      onClick: openEdit,
    },
    {
      id: 'toggle-status',
      label: 'Change status',
      onClick: (customer) => {
        setStatusError(null);
        setPendingStatusChange({
          user: customer,
          nextStatus: customer.status === 'Active' ? 'Deactivated' : 'Active',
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
        const { getZoneUserDetails } = await import('../services');
        const result = await getZoneUserDetails(userId, controller.signal);
        if (!cancelled) setUserDetails({ meters: result.meters });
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

  const pendingStatusLabel = pendingStatusChange?.nextStatus === 'Active'
    ? 'activate'
    : 'deactivate';

  const meters = userDetails?.meters ?? [];

  return (
    <section className="space-y-6">
      <PageHeader
        title="Zone User Management"
        subtitle={`Manage customers assigned to ${user?.zoneName ?? `zone ${zoneId}`}.`}
        actions={
          <button
            type="button"
            onClick={() => setIsAddOpen(true)}
            className="inline-flex items-center rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-white transition hover:bg-[var(--accent-hover)]"
          >
            + Add Customer
          </button>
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
        filters={[
          {
            key: 'status',
            accessorKey: 'status',
            label: 'Status',
            placeholder: 'All statuses',
            options: USER_STATUS_FILTER_OPTIONS,
          } as never,
        ]}
        getRowId={(customer) => customer.id}
        searchPlaceholder="Search customer ID, name, email, or phone..."
        initialPageSize={10}
        rowActions={rowActions}
        server={serverConfig}
      />

      <Modal
        isOpen={selectedUser !== null}
        onClose={closeDetails}
        title="Customer details"
        description={selectedUser ? `${selectedUser.name} · ${selectedUser.id}` : undefined}
        size="lg"
        footer={selectedUser ? (
          <>
            <button
              type="button"
              onClick={closeDetails}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-4 py-2 text-sm font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)]"
            >
              Close
            </button>
            <button
              type="button"
              onClick={() => openEdit(selectedUser)}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-4 py-2 text-sm font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)]"
            >
              Edit customer
            </button>
            <button
              type="button"
              onClick={() => {
                setStatusError(null);
                setPendingStatusChange({
                  user: selectedUser,
                  nextStatus: selectedUser.status === 'Active' ? 'Deactivated' : 'Active',
                });
              }}
              className="rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-white hover:bg-[var(--accent-hover)]"
            >
              {selectedUser.status === 'Active' ? 'Deactivate customer' : 'Activate customer'}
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
                <dt className="text-xs font-semibold uppercase tracking-wide text-[var(--text-muted)]">Name</dt>
                <dd className="mt-1 text-sm font-medium text-[var(--text-primary)]">{selectedUser.name}</dd>
              </div>
              <div>
                <dt className="text-xs font-semibold uppercase tracking-wide text-[var(--text-muted)]">Customer ID</dt>
                <dd className="mt-1 text-sm text-[var(--text-primary)]">{selectedUser.id}</dd>
              </div>
              <div>
                <dt className="text-xs font-semibold uppercase tracking-wide text-[var(--text-muted)]">Email</dt>
                <dd className="mt-1 break-all text-sm text-[var(--text-primary)]">{selectedUser.email}</dd>
              </div>
              <div>
                <dt className="text-xs font-semibold uppercase tracking-wide text-[var(--text-muted)]">Phone</dt>
                <dd className="mt-1 text-sm text-[var(--text-primary)]">{selectedUser.phone || 'Not provided'}</dd>
              </div>
              <div>
                <dt className="text-xs font-semibold uppercase tracking-wide text-[var(--text-muted)]">Zone</dt>
                <dd className="mt-1 text-sm text-[var(--text-primary)]">{selectedUser.zoneName ?? selectedUser.zoneId ?? zoneId}</dd>
              </div>
              <div>
                <dt className="text-xs font-semibold uppercase tracking-wide text-[var(--text-muted)]">Status</dt>
                <dd className="mt-1">
                  <StatusBadge status={selectedUser.status === 'Deactivated' ? 'inactive' : 'active'} />
                </dd>
              </div>
              <div>
                <dt className="text-xs font-semibold uppercase tracking-wide text-[var(--text-muted)]">Customer since</dt>
                <dd className="mt-1 text-sm text-[var(--text-primary)]">{formatCreatedAt(selectedUser.createdAtUtc)}</dd>
              </div>
            </dl>

            <div className="space-y-3">
              <div className="flex items-center justify-between gap-3">
                <h3 className="text-sm font-semibold text-[var(--text-primary)]">Assigned meters</h3>
                <span className="text-xs text-[var(--text-secondary)]">
                  {detailsLoading ? 'Loading…' : `${meters.length} ${meters.length === 1 ? 'meter' : 'meters'}`}
                </span>
              </div>
              {detailsLoading || detailsError ? null : meters.length === 0 ? (
                <EmptyState
                  title="No assigned meters"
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
          if (!isStatusSaving) {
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
        confirmLabel={pendingStatusLabel === 'activate' ? 'Activate' : 'Deactivate'}
        tone={pendingStatusLabel === 'deactivate' ? 'danger' : 'default'}
        isLoading={isStatusSaving}
      />

      <Modal
        isOpen={isAddOpen}
        onClose={() => {
          if (!isCreating) setIsAddOpen(false);
        }}
        title="Add Customer"
        description={`Create a new customer in ${user?.zoneName ?? `zone ${zoneId}`} and send their login credentials email.`}
        size="md"
        footer={(
          <>
            <button
              type="button"
              onClick={() => setIsAddOpen(false)}
              disabled={isCreating}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-4 py-2 text-sm font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)] disabled:opacity-50"
            >
              Cancel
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
          onSubmit={handleAddSubmit}
          className="space-y-4"
        >
          <FormField id="zone-customer-name" label="Full name" required error={addNameError}>
            <Input
              id="zone-customer-name"
              required
              value={addName}
              onChange={(event) => setAddName(event.target.value)}
              placeholder="e.g. Ananya Shetty"
            />
          </FormField>
          <FormField id="zone-customer-email" label="Email address" required error={addEmailError}>
            <Input
              id="zone-customer-email"
              type="email"
              required
              value={addEmail}
              onChange={(event) => setAddEmail(event.target.value)}
              placeholder="e.g. ananya@mdms.in"
            />
          </FormField>
          <FormField id="zone-customer-phone" label="Phone number">
            <Input
              id="zone-customer-phone"
              type="tel"
              value={addPhone}
              onChange={(event) => setAddPhone(event.target.value)}
              placeholder="+919845010001"
            />
          </FormField>
        </form>
      </Modal>

      <Modal
        isOpen={isEditOpen}
        onClose={() => {
          if (!isUpdating) setIsEditOpen(false);
        }}
        title="Edit Customer"
        description={`Edit customer details for ${user?.zoneName ?? `zone ${zoneId}`}.`}
        size="md"
        footer={(
          <>
            <button
              type="button"
              onClick={() => setIsEditOpen(false)}
              disabled={isUpdating}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-4 py-2 text-sm font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)] disabled:opacity-50"
            >
              Cancel
            </button>
            <button
              type="submit"
              form="zone-edit-customer-form"
              disabled={isUpdating}
              className="rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-white hover:bg-[var(--accent-hover)] disabled:opacity-50"
            >
              {isUpdating ? 'Saving…' : 'Save Changes'}
            </button>
          </>
        )}
      >
        <form
          id="zone-edit-customer-form"
          onSubmit={handleUpdateSubmit}
          className="space-y-4"
        >
          <FormField id="zone-edit-customer-name" label="Full name" required error={editNameError}>
            <Input
              id="zone-edit-customer-name"
              required
              value={editName}
              onChange={(event) => setEditName(event.target.value)}
              placeholder="e.g. Ananya Shetty"
            />
          </FormField>
          <FormField id="zone-edit-customer-email" label="Email address" required error={editEmailError}>
            <Input
              id="zone-edit-customer-email"
              type="email"
              required
              value={editEmail}
              onChange={(event) => setEditEmail(event.target.value)}
              placeholder="e.g. ananya@mdms.in"
            />
          </FormField>
          <FormField id="zone-edit-customer-phone" label="Phone number">
            <Input
              id="zone-edit-customer-phone"
              type="tel"
              value={editPhone}
              onChange={(event) => setEditPhone(event.target.value)}
              placeholder="+919845010001"
            />
          </FormField>
        </form>
      </Modal>
    </section>
  );
}
