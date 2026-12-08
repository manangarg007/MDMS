import { useTranslation } from 'react-i18next';
import { useCallback, useEffect, useMemo, useState } from 'react';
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
import { useFormSubmit } from '../../../shared/hooks/useFormSubmit';
import { useServerTable } from '../../../shared/hooks/useServerTable';
import type { TableColumn, TableRowAction } from '../../../shared/types';
import { isEmail as validateEmail, numberRange, required } from '../../../shared/utils/validators';
import { ApiClientError } from '../../../services/http';
import { ZoneLocationPicker } from '../components/ZoneLocationPicker';
import type { ZoneDto, ZoneImpactDto, ZoneStatus } from '../../../services/api/contracts';
import {
  createZone,
  getZoneDeactivationImpact,
  toggleZoneStatus,
  updateZone,
} from '../../../services/api/zonesApi';

interface ZoneFormValues {
  name: string;
  location: string;
  pincode: string;
  latitude: string;
  longitude: string;
  adminName: string;
  adminEmail: string;
  adminPhone: string;
  description: string;
}

type ZoneFormField = keyof ZoneFormValues;

type PendingZoneAction =
  | { zone: ZoneDto; kind: 'activate' }
  | { zone: ZoneDto; kind: 'deactivate'; impact: ZoneImpactDto };

const EMPTY_ZONE_FORM: ZoneFormValues = {
  name: '',
  location: '',
  pincode: '',
  latitude: '',
  longitude: '',
  adminName: '',
  adminEmail: '',
  adminPhone: '',
  description: '',
};

const STATUS_FILTER: DataTableFilter<ZoneDto> = {
  key: 'status',
  accessorKey: 'status',
  label: 'table.headers.status',
  options: [
    { label: 'Active', labelKey: 'common.active', value: 'Active' },
    { label: 'Inactive', labelKey: 'common.inactive', value: 'Deactivated' },
  ],
};

function createFormValues(zone?: ZoneDto): ZoneFormValues {
  if (!zone) return { ...EMPTY_ZONE_FORM };
  return {
    name: zone.name,
    location: zone.location,
    pincode: zone.pincode,
    latitude: zone.latitude !== null ? String(zone.latitude) : '',
    longitude: zone.longitude !== null ? String(zone.longitude) : '',
    adminName: zone.adminName ?? '',
    adminEmail: '',
    adminPhone: '',
    description: zone.description ?? '',
  };
}

const ZONE_COLUMNS: TableColumn<ZoneDto>[] = [
  { key: 'code', accessorKey: 'code', header: 'columns.zoneId', sortable: true },
  {
    key: 'name',
    accessorKey: 'name',
    header: 'columns.zoneName',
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
  { key: 'location', accessorKey: 'location', header: 'columns.location', sortable: true },
  { key: 'pincode', accessorKey: 'pincode', header: 'columns.pincode', sortable: true },
  {
    key: 'adminName',
    accessorKey: 'adminName',
    header: 'columns.admin',
    sortable: true,
    render: (zone) => zone.adminName ?? '—',
  },
  {
    key: 'totalMeters',
    accessorKey: 'totalMeters',
    header: 'table.headers.meterCount',
    sortable: true,
    align: 'right',
    render: (zone) => zone.totalMeters.toLocaleString('en-IN'),
  },
  {
    key: 'status',
    accessorKey: 'status',
    header: 'table.headers.status',
    sortable: true,
    render: (zone) => (
      <StatusBadge status={zone.status === 'Deactivated' ? 'inactive' : 'active'} />
    ),
  },
];

export default function EnterpriseZonesPage() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const { showToast } = useToast();
  const table = useServerTable<ZoneDto>('/api/zones', {
    pageSize: 10,
    sortField: 'name',
    sortOrder: 'asc',
  });
  const [refreshKey, setRefreshKey] = useState(0);

  const [isFormOpen, setIsFormOpen] = useState(false);
  const [editingZone, setEditingZone] = useState<ZoneDto | null>(null);
  const [formValues, setFormValues] = useState<ZoneFormValues>(() => createFormValues());
  const [fieldErrors, setFieldErrors] = useState<Partial<Record<ZoneFormField, string>>>({});

  const [isImpactLoading, setIsImpactLoading] = useState(false);
  const [pendingAction, setPendingAction] = useState<PendingZoneAction | null>(null);
  const [isActionLoading, setIsActionLoading] = useState(false);

  const { setQuery: setTableQuery } = table;
  useEffect(() => {
    if (refreshKey > 0) {
      setTableQuery({});
    }
  }, [refreshKey, setTableQuery]);

  const openCreateModal = useCallback(() => {
    setEditingZone(null);
    setFormValues(createFormValues());
    setFieldErrors({});
    setIsFormOpen(true);
  }, []);

  const openEditModal = useCallback((zone: ZoneDto) => {
    setEditingZone(zone);
    setFormValues(createFormValues(zone));
    setFieldErrors({});
    setIsFormOpen(true);
  }, []);

  const closeForm = useCallback(() => {
    setIsFormOpen(false);
    setEditingZone(null);
    setFieldErrors({});
  }, []);

  const { submit: submitZoneForm, isSaving } = useFormSubmit(
    async () => {
      let parsedLat: number | null = null;
      if (formValues.latitude.trim().length > 0) {
        parsedLat = Number(formValues.latitude);
      }

      let parsedLng: number | null = null;
      if (formValues.longitude.trim().length > 0) {
        parsedLng = Number(formValues.longitude);
      }

      try {
        if (editingZone) {
          await updateZone(editingZone.id, {
            name: formValues.name.trim(),
            location: formValues.location.trim(),
            pincode: formValues.pincode.trim(),
            description: formValues.description.trim() || undefined,
            latitude: parsedLat,
            longitude: parsedLng,
            adminId: editingZone.adminId,
            concurrencyToken: editingZone.concurrencyToken,
          });
        } else {
          await createZone({
            name: formValues.name.trim(),
            location: formValues.location.trim(),
            pincode: formValues.pincode.trim(),
            description: formValues.description.trim() || undefined,
            latitude: parsedLat,
            longitude: parsedLng,
            adminName: formValues.adminName.trim(),
            adminEmail: formValues.adminEmail.trim(),
            adminPhone: formValues.adminPhone.trim() || undefined,
          });
        }

        setIsFormOpen(false);
        setEditingZone(null);
        setRefreshKey((current) => current + 1);
      } catch (err: unknown) {
        if (err instanceof ApiClientError && err.fieldErrors) {
          setFieldErrors(err.fieldErrors as Partial<Record<ZoneFormField, string>>);
        }
        throw err;
      }
    },
    {
      successMessage: editingZone ? 'Zone updated successfully.' : 'Zone created successfully.',
      errorMessage: 'Unable to save zone.',
    },
  );

  function handleFormSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();

    const errors: Partial<Record<ZoneFormField, string>> = {};

    const nameErr = required(formValues.name, 'Zone name');
    if (nameErr) errors.name = nameErr;

    const locationErr = required(formValues.location, 'Location');
    if (locationErr) errors.location = locationErr;

    const pincodeErr = required(formValues.pincode, 'Pincode');
    if (pincodeErr) errors.pincode = pincodeErr;

    if (formValues.latitude.trim().length > 0) {
      const latNum = Number(formValues.latitude);
      const latErr = numberRange(latNum, -90, 90, 'Latitude');
      if (latErr) errors.latitude = latErr;
    }

    if (formValues.longitude.trim().length > 0) {
      const lngNum = Number(formValues.longitude);
      const lngErr = numberRange(lngNum, -180, 180, 'Longitude');
      if (lngErr) errors.longitude = lngErr;
    }

    if (!editingZone) {
      const adminNameErr = required(formValues.adminName, 'Zone admin name');
      if (adminNameErr) errors.adminName = adminNameErr;

      const adminEmailRequiredErr = required(formValues.adminEmail, 'Zone admin email');
      const adminEmailFormatErr = adminEmailRequiredErr ?? validateEmail(formValues.adminEmail);
      if (adminEmailFormatErr) errors.adminEmail = adminEmailFormatErr;
    }

    if (Object.keys(errors).length > 0) {
      setFieldErrors(errors);
      return;
    }

    setFieldErrors({});
    void submitZoneForm();
  }

  async function handleConfirmAction() {
    if (!pendingAction) return;
    setIsActionLoading(true);

    const { zone, kind } = pendingAction;

    try {
      const nextStatus: ZoneStatus = kind === 'activate' ? 'Active' : 'Deactivated';
      await toggleZoneStatus(zone.id, nextStatus, zone.concurrencyToken);
      showToast({
        type: 'success',
        message: `Zone "${zone.name}" ${kind === 'activate' ? 'activated' : 'deactivated'}.`,
      });

      setPendingAction(null);
      setRefreshKey((current) => current + 1);
    } catch (err: unknown) {
      const message = err instanceof Error ? err.message : 'Unable to update zone status.';
      showToast({ type: 'error', message });
    } finally {
      setIsActionLoading(false);
    }
  }

  const openDeactivateModal = useCallback(async (zone: ZoneDto) => {
    if (isImpactLoading) return;
    setIsImpactLoading(true);
    try {
      const impact = await getZoneDeactivationImpact(zone.id);
      setPendingAction({ zone, kind: 'deactivate', impact });
    } catch (error: unknown) {
      showToast({
        type: 'error',
        message: error instanceof Error ? error.message : 'Unable to load the zone deactivation impact.',
      });
    } finally {
      setIsImpactLoading(false);
    }
  }, [isImpactLoading, showToast]);

  const rowActions = useMemo<TableRowAction<ZoneDto>[]>(
    () => [
      {
        id: 'view-details',
        label: 'buttons.viewDetails',
        onClick: (zone) => navigate(`/enterprise/zones/${encodeURIComponent(zone.id)}`),
      },
      {
        id: 'edit',
        label: 'buttons.edit',
        onClick: openEditModal,
      },
      {
        id: 'deactivate',
        label: 'buttons.deactivate',
        tone: 'danger',
        hidden: (zone) => zone.status === 'Deactivated',
        disabled: isImpactLoading,
        onClick: (zone) => void openDeactivateModal(zone),
      },
      {
        id: 'activate',
        label: 'buttons.activate',
        hidden: (zone) => zone.status === 'Active',
        disabled: isImpactLoading,
        onClick: (zone) => setPendingAction({ zone, kind: 'activate' }),
      },
    ],
    [isImpactLoading, navigate, openDeactivateModal, openEditModal],
  );

  const serverConfig = useMemo<DataTableServerConfig<ZoneDto>>(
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
    pendingAction?.kind === 'activate' ? 'Activate zone' : 'Deactivate zone';

  const confirmMessage = pendingAction
    ? pendingAction.kind === 'activate'
      ? `Activate "${pendingAction.zone.name}" (${pendingAction.zone.code}) so its operations resume?`
      : `Deactivate "${pendingAction.zone.name}" (${pendingAction.zone.code})? This zone has ${pendingAction.impact.totalMeters} meters, including ${pendingAction.impact.activeMeters} active meters, and ${pendingAction.impact.customerCount} customers.`
    : '';

  return (
    <section className="space-y-6">
      <PageHeader
        title={t('navigation.zoneManagement')}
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

      <DataTable<ZoneDto>
        columns={ZONE_COLUMNS}
        filters={[STATUS_FILTER]}
        searchPlaceholder={t('common.searchZones')}
        getRowId={(zone) => zone.id}
        rowActions={rowActions}
        server={serverConfig}
        emptyTitle="No zones found"
        emptyDescription="Try adjusting your search or status filter, or create a new zone."
      />

      <Modal
        isOpen={isFormOpen}
        onClose={() => {
          if (!isSaving) closeForm();
        }}
        title={editingZone ? t('actions.editZone') : t('actions.addZone')}
        description={
          editingZone
            ? `Update configuration for ${editingZone.name} (${editingZone.code}).`
            : 'Register a new distribution zone and email an account setup link if you create a new zone administrator.'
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
              {t('buttons.cancel')}
            </button>
            <button
              type="submit"
              form="enterprise-zone-form"
              disabled={isSaving}
              className="rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-white hover:bg-[var(--accent-hover)] disabled:cursor-not-allowed disabled:opacity-50"
            >
              {isSaving ? t('buttons.saving') : editingZone ? 'Save Changes' : 'Create Zone'}
            </button>
          </>
        }
      >
        <form
          id="enterprise-zone-form"
          onSubmit={handleFormSubmit}
          noValidate
          className="grid gap-4 sm:grid-cols-2"
        >
          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            {t('columns.zoneName')}
            <input
              required
              value={formValues.name}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, name: event.target.value }))
              }
              placeholder="e.g. Mangalore"
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
            {fieldErrors.name ? (
              <span className="text-xs text-[var(--status-danger)]">{fieldErrors.name}</span>
            ) : null}
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            {t('columns.location')}
            <input
              required
              value={formValues.location}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, location: event.target.value }))
              }
              placeholder="e.g. Mangalore, Dakshina Kannada"
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
            {fieldErrors.location ? (
              <span className="text-xs text-[var(--status-danger)]">{fieldErrors.location}</span>
            ) : null}
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            {t('columns.pincode')}
            <input
              required
              value={formValues.pincode}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, pincode: event.target.value }))
              }
              placeholder="e.g. 575001"
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
            {fieldErrors.pincode ? (
              <span className="text-xs text-[var(--status-danger)]">{fieldErrors.pincode}</span>
            ) : null}
          </label>

          <div className="space-y-1.5 text-sm font-medium text-[var(--text-primary)] sm:col-span-2">
            {t('map.selectLocation')}
            <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
              <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
                {t('forms.latitude')}
                <input
                  type="number"
                  step="any"
                  min="-90"
                  max="90"
                  value={formValues.latitude}
                  onChange={(event) =>
                    setFormValues((current) => ({ ...current, latitude: event.target.value }))
                  }
                  placeholder="-90 to 90"
                  className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
                />
                {fieldErrors.latitude ? (
                  <span className="text-xs text-[var(--status-danger)]">{fieldErrors.latitude}</span>
                ) : null}
              </label>
              <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
                {t('forms.longitude')}
                <input
                  type="number"
                  step="any"
                  min="-180"
                  max="180"
                  value={formValues.longitude}
                  onChange={(event) =>
                    setFormValues((current) => ({ ...current, longitude: event.target.value }))
                  }
                  placeholder="-180 to 180"
                  className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
                />
                {fieldErrors.longitude ? (
                  <span className="text-xs text-[var(--status-danger)]">{fieldErrors.longitude}</span>
                ) : null}
              </label>
            </div>
            <ZoneLocationPicker
              latitude={formValues.latitude}
              longitude={formValues.longitude}
              onChange={(latitude, longitude) => {
                setFormValues((current) => ({ ...current, latitude, longitude }));
                setFieldErrors((current) => ({ ...current, latitude: undefined, longitude: undefined }));
              }}
            />
          </div>

          {!editingZone ? (
            <>
              <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
                {t('forms.zoneAdminName')}
                <input
                  required
                  value={formValues.adminName}
                  onChange={(event) =>
                    setFormValues((current) => ({ ...current, adminName: event.target.value }))
                  }
                  placeholder="e.g. Sagar Joshi"
                  className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
                />
                {fieldErrors.adminName ? (
                  <span className="text-xs text-[var(--status-danger)]">{fieldErrors.adminName}</span>
                ) : null}
              </label>

              <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
                {t('forms.zoneAdminEmail')}
                <input
                  type="email"
                  required
                  value={formValues.adminEmail}
                  onChange={(event) =>
                    setFormValues((current) => ({ ...current, adminEmail: event.target.value }))
                  }
                  placeholder="e.g. sagar.zone@mdms.in"
                  className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
                />
                {fieldErrors.adminEmail ? (
                  <span className="text-xs text-[var(--status-danger)]">{fieldErrors.adminEmail}</span>
                ) : null}
              </label>

              <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)] sm:col-span-2">
                Zone Admin Phone (optional)
                <input
                  value={formValues.adminPhone}
                  onChange={(event) =>
                    setFormValues((current) => ({ ...current, adminPhone: event.target.value }))
                  }
                  placeholder="e.g. +91-98450-12345"
                  className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
                />
                {fieldErrors.adminPhone ? (
                  <span className="text-xs text-[var(--status-danger)]">{fieldErrors.adminPhone}</span>
                ) : null}
              </label>
            </>
          ) : null}

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)] sm:col-span-2">
            {t('forms.description')}
            <textarea
              rows={3}
              value={formValues.description}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, description: event.target.value }))
              }
              placeholder="Feeder coverage and operational notes..."
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
            {fieldErrors.description ? (
              <span className="text-xs text-[var(--status-danger)]">{fieldErrors.description}</span>
            ) : null}
          </label>
        </form>
      </Modal>

      {isImpactLoading && (
        <p role="status" className="text-sm text-[var(--text-secondary)]">Checking zone deactivation impact...</p>
      )}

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
