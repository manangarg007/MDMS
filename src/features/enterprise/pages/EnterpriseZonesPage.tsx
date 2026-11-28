import { useCallback, useMemo, useState } from 'react';
import type { FormEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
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
import type { TableColumn, TableRowAction, Zone, ZoneStatus } from '../../../shared/types';
import {
  createZone,
  deleteZone,
  getEnterpriseZonesPage,
  updateZone,
  updateZoneStatus,
} from '../services';

type ZoneActionKind = 'deactivate' | 'activate' | 'delete';

interface ZoneFormValues {
  name: string;
  location: string;
  pincode: string;
  adminId: string;
  adminName: string;
  totalMeters: string;
  status: ZoneStatus;
  description: string;
}

interface PendingZoneAction {
  zone: Zone;
  kind: ZoneActionKind;
}

const EMPTY_ZONE_FORM: ZoneFormValues = {
  name: '',
  location: '',
  pincode: '',
  adminId: '',
  adminName: '',
  totalMeters: '0',
  status: 'active',
  description: '',
};

const STATUS_FILTER: DataTableFilter<Zone> = {
  key: 'status',
  accessorKey: 'status',
  label: 'Status',
  options: [
    { label: 'Active', value: 'active' },
    { label: 'Inactive', value: 'deactivated' },
  ],
};

function isZoneStatus(value: string): value is ZoneStatus {
  return value === 'active' || value === 'deactivated';
}

function getZoneStatusFilter(query: JsonServerTableQuery): ZoneStatus | undefined {
  const value = query.filters?.status;
  return typeof value === 'string' && isZoneStatus(value) ? value : undefined;
}

function createFormValues(zone?: Zone): ZoneFormValues {
  if (!zone) return { ...EMPTY_ZONE_FORM };
  return {
    name: zone.name,
    location: zone.location,
    pincode: zone.pincode,
    adminId: zone.adminId,
    adminName: zone.adminName ?? '',
    totalMeters: String(zone.totalMeters),
    status: zone.status,
    description: zone.description ?? '',
  };
}

const ZONE_COLUMNS: TableColumn<Zone>[] = [
  { key: 'id', accessorKey: 'id', header: 'Zone ID', sortable: true },
  {
    key: 'name',
    accessorKey: 'name',
    header: 'Zone Name',
    sortable: true,
    render: (zone) => (
      <Link
        to={`/enterprise/zones/${encodeURIComponent(zone.id)}`}
        className="font-medium text-[var(--accent-text)] hover:underline"
      >
        {zone.name}
      </Link>
    ),
  },
  { key: 'location', accessorKey: 'location', header: 'Location', sortable: true },
  { key: 'pincode', accessorKey: 'pincode', header: 'Pincode', sortable: true },
  {
    key: 'adminName',
    accessorKey: 'adminName',
    header: 'Zone Admin',
    sortable: true,
    render: (zone) => zone.adminName || zone.adminId,
  },
  {
    key: 'totalMeters',
    accessorKey: 'totalMeters',
    header: 'Meters',
    sortable: true,
    align: 'right',
    render: (zone) => zone.totalMeters.toLocaleString('en-IN'),
  },
  {
    key: 'status',
    accessorKey: 'status',
    header: 'Status',
    sortable: true,
    render: (zone) => (
      <StatusBadge status={zone.status === 'deactivated' ? 'inactive' : zone.status} />
    ),
  },
];

export default function EnterpriseZonesPage() {
  const navigate = useNavigate();
  const { showToast } = useToast();

  const [query, setQuery] = useState<JsonServerTableQuery>({
    page: 1,
    limit: 10,
    sortBy: 'id',
    sortOrder: 'asc',
  });
  const [refreshKey, setRefreshKey] = useState(0);

  const [isFormOpen, setIsFormOpen] = useState(false);
  const [editingZone, setEditingZone] = useState<Zone | null>(null);
  const [formValues, setFormValues] = useState<ZoneFormValues>(EMPTY_ZONE_FORM);
  const [isSaving, setIsSaving] = useState(false);

  const [pendingAction, setPendingAction] = useState<PendingZoneAction | null>(null);
  const [isActionLoading, setIsActionLoading] = useState(false);

  const openCreateModal = useCallback(() => {
    setEditingZone(null);
    setFormValues({ ...EMPTY_ZONE_FORM });
    setIsFormOpen(true);
  }, []);

  const openEditModal = useCallback((zone: Zone) => {
    setEditingZone(zone);
    setFormValues(createFormValues(zone));
    setIsFormOpen(true);
  }, []);

  const closeForm = useCallback(() => {
    if (!isSaving) {
      setIsFormOpen(false);
    }
  }, [isSaving]);

  const loadZones = useCallback(
    (tableQuery: JsonServerTableQuery, signal: AbortSignal) =>
      getEnterpriseZonesPage(
        {
          page: tableQuery.page,
          limit: tableQuery.limit,
          sortBy: tableQuery.sortBy,
          sortOrder: tableQuery.sortOrder,
          search: tableQuery.search,
          status: getZoneStatusFilter(tableQuery),
        },
        signal,
      ),
    [],
  );

  const serverConfig = useMemo<DataTableServerConfig<Zone>>(
    () => ({
      loadPage: loadZones,
      query,
      onQueryChange: setQuery,
      refreshKey,
    }),
    [loadZones, query, refreshKey],
  );

  const rowActions = useMemo<TableRowAction<Zone>[]>(
    () => [
      {
        id: 'view',
        label: 'View Details',
        onClick: (zone) => navigate(`/enterprise/zones/${encodeURIComponent(zone.id)}`),
      },
      {
        id: 'edit',
        label: 'Edit',
        onClick: openEditModal,
      },
      {
        id: 'deactivate',
        label: 'Deactivate',
        hidden: (zone) => zone.status === 'deactivated',
        onClick: (zone) => setPendingAction({ zone, kind: 'deactivate' }),
      },
      {
        id: 'activate',
        label: 'Activate',
        hidden: (zone) => zone.status === 'active',
        onClick: (zone) => setPendingAction({ zone, kind: 'activate' }),
      },
      {
        id: 'delete',
        label: 'Delete',
        variant: 'danger',
        onClick: (zone) => setPendingAction({ zone, kind: 'delete' }),
      },
    ],
    [navigate, openEditModal],
  );

  async function handleSaveZone(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setIsSaving(true);

    const parsedMeters = Number(formValues.totalMeters);
    const totalMeters = Number.isFinite(parsedMeters) && parsedMeters >= 0 ? Math.trunc(parsedMeters) : 0;

    try {
      if (editingZone) {
        await updateZone(editingZone.id, {
          name: formValues.name.trim(),
          location: formValues.location.trim(),
          pincode: formValues.pincode.trim(),
          adminId: formValues.adminId.trim(),
          adminName: formValues.adminName.trim() || undefined,
          totalMeters,
          status: formValues.status,
          description: formValues.description.trim() || undefined,
        });
        showToast({ type: 'success', message: `Zone "${formValues.name.trim()}" updated.` });
      } else {
        await createZone({
          name: formValues.name.trim(),
          location: formValues.location.trim(),
          pincode: formValues.pincode.trim(),
          adminId: formValues.adminId.trim(),
          adminName: formValues.adminName.trim() || undefined,
          totalMeters,
          status: formValues.status,
          description: formValues.description.trim() || undefined,
        });
        showToast({ type: 'success', message: `Zone "${formValues.name.trim()}" created.` });
      }

      setIsFormOpen(false);
      setRefreshKey((current) => current + 1);
    } catch (err: unknown) {
      const message = err instanceof Error ? err.message : 'Unable to save zone.';
      showToast({ type: 'error', message });
    } finally {
      setIsSaving(false);
    }
  }

  async function handleConfirmAction() {
    if (!pendingAction) return;
    setIsActionLoading(true);

    const { zone, kind } = pendingAction;

    try {
      if (kind === 'delete') {
        await deleteZone(zone.id);
        showToast({ type: 'success', message: `Zone "${zone.name}" deleted.` });
      } else {
        const nextStatus: ZoneStatus = kind === 'activate' ? 'active' : 'deactivated';
        await updateZoneStatus(zone.id, nextStatus);
        showToast({
          type: 'success',
          message: `Zone "${zone.name}" ${kind === 'activate' ? 'activated' : 'deactivated'}.`,
        });
      }

      setPendingAction(null);
      setRefreshKey((current) => current + 1);
    } catch (err: unknown) {
      const message = err instanceof Error ? err.message : 'Unable to update zone.';
      showToast({ type: 'error', message });
    } finally {
      setIsActionLoading(false);
    }
  }

  const confirmTitle =
    pendingAction?.kind === 'delete'
      ? 'Delete zone'
      : pendingAction?.kind === 'activate'
        ? 'Activate zone'
        : 'Deactivate zone';

  const confirmMessage = pendingAction
    ? pendingAction.kind === 'delete'
      ? `Are you sure you want to permanently delete "${pendingAction.zone.name}" (${pendingAction.zone.id})?`
      : pendingAction.kind === 'activate'
        ? `Activate "${pendingAction.zone.name}" (${pendingAction.zone.id}) so its operations resume?`
        : `Deactivate "${pendingAction.zone.name}" (${pendingAction.zone.id})?`
    : '';

  return (
    <section className="space-y-6">
      <PageHeader
        title="Zone Management"
        subtitle="Create, configure, and monitor distribution zones across the organization."
        actions={
          <button
            type="button"
            onClick={openCreateModal}
            className="inline-flex items-center rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-white transition hover:bg-[var(--accent-hover)]"
          >
            + Add Zone
          </button>
        }
      />

      <DataTable<Zone>
        columns={ZONE_COLUMNS}
        filters={[STATUS_FILTER]}
        searchPlaceholder="Search zones by ID, name, location, pincode, or admin..."
        getRowId={(zone) => zone.id}
        rowActions={rowActions}
        server={serverConfig}
        emptyTitle="No zones found"
        emptyDescription="Try adjusting your search or status filter, or create a new zone."
      />

      <Modal
        isOpen={isFormOpen}
        onClose={closeForm}
        title={editingZone ? 'Edit Zone' : 'Add Zone'}
        description={
          editingZone
            ? `Update configuration for ${editingZone.name} (${editingZone.id}).`
            : 'Register a new distribution zone and assign a zone administrator.'
        }
        size="lg"
        footer={
          <>
            <button
              type="button"
              onClick={closeForm}
              disabled={isSaving}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-4 py-2 text-sm font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)] disabled:opacity-50"
            >
              Cancel
            </button>
            <button
              type="submit"
              form="enterprise-zone-form"
              disabled={isSaving}
              className="rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-white hover:bg-[var(--accent-hover)] disabled:cursor-not-allowed disabled:opacity-50"
            >
              {isSaving ? 'Saving…' : editingZone ? 'Save Changes' : 'Create Zone'}
            </button>
          </>
        }
      >
        <form
          id="enterprise-zone-form"
          onSubmit={(event) => void handleSaveZone(event)}
          className="grid gap-4 sm:grid-cols-2"
        >
          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            Zone Name
            <input
              required
              value={formValues.name}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, name: event.target.value }))
              }
              placeholder="e.g. Mangalore"
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            Location
            <input
              required
              value={formValues.location}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, location: event.target.value }))
              }
              placeholder="e.g. Mangalore, Dakshina Kannada"
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            Pincode
            <input
              required
              value={formValues.pincode}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, pincode: event.target.value }))
              }
              placeholder="e.g. 575001"
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            Zone Admin ID
            <input
              required
              value={formValues.adminId}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, adminId: event.target.value }))
              }
              placeholder="e.g. ZA01"
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            Zone Admin Name
            <input
              value={formValues.adminName}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, adminName: event.target.value }))
              }
              placeholder="e.g. Sagar Joshi"
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            Total Meters
            <input
              type="number"
              min="0"
              value={formValues.totalMeters}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, totalMeters: event.target.value }))
              }
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            Status
            <select
              value={formValues.status}
              onChange={(event) => {
                const nextStatus = event.target.value;
                if (isZoneStatus(nextStatus)) {
                  setFormValues((current) => ({ ...current, status: nextStatus }));
                }
              }}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            >
              <option value="active">Active</option>
              <option value="deactivated">Inactive</option>
            </select>
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)] sm:col-span-2">
            Description
            <textarea
              rows={3}
              value={formValues.description}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, description: event.target.value }))
              }
              placeholder="Feeder coverage and operational notes..."
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
          </label>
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
        confirmLabel={
          pendingAction?.kind === 'delete'
            ? 'Delete'
            : pendingAction?.kind === 'activate'
              ? 'Activate'
              : 'Deactivate'
        }
        tone={pendingAction?.kind === 'delete' ? 'danger' : 'default'}
        isLoading={isActionLoading}
      />
    </section>
  );
}
