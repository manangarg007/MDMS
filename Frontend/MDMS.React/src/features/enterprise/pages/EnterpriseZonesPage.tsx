import { useCallback, useEffect, useMemo, useState } from 'react';
import { toast } from 'react-toastify';
import { useServerTable } from "../../../shared/hooks/useServerTable";
import type { ZoneDto } from '../../services/api/contracts';
import { createZone, updateZone, toggleZoneStatus, getZones } from "../../../services/api/zonesApi";
import { backendHttp } from "../../../services/http";
import { fetchBackendTablePage } from "../../../services/tableQuery";
import type { FilterParams, FilterValue, SortOrder } from '../../shared/types';
import { v4 as uuidv4 } from 'crypto';

interface ZoneFormValues {
  code: string;
  name: string;
  description: string;
  latitude: number;
  longitude: number;
  adminName: string;
  adminEmail: string;
}

interface ZoneTableState {
  page: number;
  pageSize: number;
  sortField?: string;
  sortOrder: SortOrder;
  search: string;
  filters: FilterParams;
}

interface UseEnterpriseZonesResult {
  zones: ZoneDto[];
  total: number;
  loading: boolean;
  error: string | null;
  setPage: (page: number) => void;
  setQuery: (query: Partial<ZoneTableState>) => void;
  setPageSize: (pageSize: number) => void;
  setSort: (field?: string, order?: SortOrder) => void;
  setSortField: (field?: string) => void;
  setSortOrder: (order: SortOrder) => void;
  setSearch: (search: string) => void;
  setFilters: (filters: FilterParams) => void;
  setFilter: (field: string, value: FilterValue) => void;
}

const DEFAULT_PAGE_SIZE = 10;

export function useEnterpriseZones(options: { scope?: Record<string, any> } = {}): UseEnterpriseZonesResult {
  const [zones, setZones] = useState<ZoneDto[]>([]);
  const [total, setTotal] = useState(0);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [scope, setScope] = useState<any>({});

  const { scope: scopeFromOptions } = options;
  if (scopeFromOptions) {
    setScope(scopeFromOptions);
  }

  const loadZones = useCallback(async (reload?: boolean) => {
    setLoading(true);
    setError(null);
    try {
      const result = await getZones(undefined, undefined, { scope });
      setZones(result.items);
      setTotal(result.totalCount);
    } catch (err: any) {
      setError(err.message || 'Failed to load zones');
      toast.error('Failed to load zones. Please try again.');
    } finally {
      setLoading(false);
    }
  }, [scope]);

  useEffect(() => {
    loadZones();
  }, [loadZones]);

  const handleCreate = async (values: ZoneFormValues) => {
    setLoading(true);
    setError(null);
    try {
      const result = await createZone({
        code: values.code,
        name: values.name,
        description: values.description,
        latitude: values.latitude,
        longitude: values.longitude,
        adminName: values.adminName,
        adminEmail: values.adminEmail,
      });
      setZones(prev => [...prev, result]);
      setTotal(prev => prev + 1);
      toast.success('Zone created successfully');
      loadZones();
    } catch (err: any) {
      setError(err.message || 'Failed to create zone');
      toast.error(err.message || 'Failed to create zone. Please try again.');
    } finally {
      setLoading(false);
    }
  };

  const handleUpdate = async (id: string, values: ZoneFormValues) => {
    setLoading(true);
    setError(null);
    try {
      const result = await updateZone(id, {
        code: values.code,
        name: values.name,
        description: values.description,
        latitude: values.latitude,
        longitude: values.longitude,
      });
      setZones(prev => prev.map(z => z.id === id ? result : z));
      toast.success('Zone updated successfully');
      loadZones();
    } catch (err: any) {
      setError(err.message || 'Failed to update zone');
      toast.error(err.message || 'Failed to update zone. Please try again.');
    } finally {
      setLoading(false);
    }
  };

  const handleStatusToggle = async (id: string, currentStatus: string) => {
    const newStatus = currentStatus === 'Active' ? 'Deactivated' : 'Active';
    if (window.confirm(`Are you sure you want to ${newStatus.toLowerCase()} this zone?\nThis zone has ${zones.find(z => z.id === id)?.totalMeters ?? 0} meters.`)) {
      setLoading(true);
      setError(null);
      try {
        const result = await toggleZoneStatus(id, newStatus as 'Active' | 'Deactivated');
        setZones(prev => prev.map(z => z.id === id ? result : z));
        toast.success(`Zone ${newStatus.toLowerCase()}d successfully`);
        loadZones();
      } catch (err: any) {
        setError(err.message || 'Failed to toggle zone status');
        toast.error(err.message || 'Failed to toggle zone status. Please try again.');
      } finally {
        setLoading(false);
      }
    }
  };

  return {
    zones,
    total,
    loading,
    error,
    setPage: (page: number) => { /* page state managed locally */ },
    setQuery: (query: Partial<ZoneTableState>) => { /* query state managed locally */ },
    setPageSize: (pageSize: number) => { /* page size state managed locally */ },
    setSort: (field?: string, order?: SortOrder) => { /* sort state managed locally */ },
    setSortField: (field?: string) => { /* sort field state managed locally */ },
    setSortOrder: (order: SortOrder) => { /* sort order state managed locally */ },
    setSearch: (search: string) => { /* search state managed locally */ },
    setFilters: (filters: FilterParams) => { /* filters state managed locally */ },
    setFilter: (field: string, value: FilterValue) => { /* filter state managed locally */ },
  };
}

export interface ZoneTableState {
  page: number;
  pageSize: number;
  sortField?: string;
  sortOrder: SortOrder;
  search: string;
  filters: FilterParams;
}

interface ZoneFormErrors {
  code?: string;
  name?: string;
  latitude?: string;
  longitude?: string;
}

interface ZoneFormValues {
  code: string;
  name: string;
  description: string;
  latitude: number;
  longitude: number;
  adminName: string;
  adminEmail: string;
}

function useZoneFormValidation(values: ZoneFormValues): ZoneFormErrors {
  const errors: ZoneFormErrors = {};
  
  if (!values.code?.trim()) {
    errors.code = 'Code is required';
  }
  
  if (!values.name?.trim()) {
    errors.name = 'Name is required';
  }
  
  if (values.latitude < -90 || values.latitude > 90) {
    errors.latitude = 'Latitude must be between -90 and 90';
  }
  
  if (values.longitude < -180 || values.longitude > 180) {
    errors.longitude = 'Longitude must be between -180 and 180';
  }
  
  if (!values.adminName?.trim()) {
    errors.adminName = 'Admin name is required';
  }
  
  if (!values.adminEmail?.trim() || !/@/.test(values.adminEmail)) {
    errors.adminEmail = 'Valid admin email is required';
  }
  
  return errors;
}

export function ZoneStatusBadge(status: string) {
  const color = status === 'Active' ? 'green' : 'red';
  return (
    <span style={{ color, fontWeight: 'bold' }}>
      {status}
    </span>
  );
}

export function useZoneFormValidation_v2(values: ZoneFormValues): ZoneFormErrors {
  const errors: ZoneFormErrors = {};
  
  if (!values.code?.trim()) {
    errors.code = 'Code is required';
  }
  
  if (!values.name?.trim()) {
    errors.name = 'Name is required';
  }
  
  if (values.latitude < -90 || values.latitude > 90) {
    errors.latitude = 'Latitude must be between -90 and 90';
  }
  
  if (values.longitude < -180 || values.longitude > 180) {
    errors.longitude = 'Longitude must be between -180 and 180';
  }
  
  if (!values.adminName?.trim()) {
    errors.adminName = 'Admin name is required';
  }
  
  if (!values.adminEmail?.trim() || !/@/.test(values.adminEmail)) {
    errors.adminEmail = 'Valid admin email is required';
  }
  
  return errors;
}

export function ZoneForm({
  onSubmit,
  initialValues,
  isSaving,
  onClose,
}: {
  onSubmit: (values: ZoneFormValues) => void;
  initialValues: ZoneFormValues;
  isSaving: boolean;
  onClose?: () => void;
}) {
  const [errors, setErrors] = useState<ZoneFormErrors>({});
  const [edited, setEdited] = useState<ZoneFormValues>(initialValues);
  
  const handleChange = (e: React.ChangeEvent<HTMLInputElement | HTMLTextAreaElement>) => {
    const { name, value } = e.target;
    setEdited(prev => ({ ...prev, [name]: value as any }));
  };
  
  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    const validationErrors = useZoneFormValidation_v2(edited);
    setErrors(validationErrors);
    if (Object.keys(validationErrors).length === 0) {
      onSubmit(edited);
      if (onClose) onClose();
    }
  };
  
  return (
    <form onSubmit={handleSubmit} disabled={isSaving}>
      <div className="form-group">
        <label>Code</label>
        <input
          type="text"
          name="code"
          value={edited.code}
          onChange={handleChange}
          disabled={isSaving}
          required
        />
        {errors.code && <span className="error">{errors.code}</span>}
      </div>
      
      <div className="form-group">
        <label>Name</label>
        <input
          type="text"
          name="name"
          value={edited.name}
          onChange={handleChange}
          disabled={isSaving}
          required
        />
        {errors.name && <span className="error">{errors.name}</span>}
      </div>
      
      <div className="form-group">
        <label>Description</label>
        <textarea
          name="description"
          value={edited.description || ''}
          onChange={handleChange}
          disabled={isSaving}
        />
      </div>
      
      <div className="form-group">
        <label>Latitude</label>
        <input
          type="number"
          name="latitude"
          value={edited.latitude}
          onChange={handleChange}
          disabled={isSaving}
          step="any"
          min="-90"
          max="90"
          required
        />
        {errors.latitude && <span className="error">{errors.latitude}</span>}
      </div>
      
      <div className="form-group">
        <label>Longitude</label>
        <input
          type="number"
          name="longitude"
          value={edited.longitude}
          onChange={handleChange}
          disabled={isSaving}
          step="any"
          min="-180"
          max="180"
          required
        />
        {errors.longitude && <span className="error">{errors.longitude}</span>}
      </div>
      
      <div className="form-group">
        <label>Admin Name</label>
        <input
          type="text"
          name="adminName"
          value={edited.adminName}
          onChange={handleChange}
          disabled={isSaving}
          required
        />
        {errors.adminName && <span className="error">{errors.adminName}</span>}
      </div>
      
      <div className="form-group">
        <label>Admin Email</label>
        <input
          type="email"
          name="adminEmail"
          value={edited.adminEmail}
          onChange={handleChange}
          disabled={isSaving}
          required
        />
        {errors.adminEmail && <span className="error">{errors.adminEmail}</span>}
      </div>
      
      <button type="submit" disabled={isSaving}>
        {isSaving ? 'Saving...' : 'Save'}
      </button>
      <button type="button" onClick={onClose} disabled={isSaving}>
        Cancel
      </button>
    </form>
  );
}

export default useEnterpriseZones;