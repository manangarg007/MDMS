import axios from 'axios';
import type { InternalAxiosRequestConfig } from 'axios';

const AUTH_SESSION_KEY = 'mdms_auth_session';
const SCOPE_DENIED_METER_ID = '__zone_scope_denied__';
const ZONE_ID_COLLECTIONS = new Set(['users', 'meters', 'alerts', 'settings']);

interface StoredZoneSession {
  role: 'zone';
  zoneId: string;
}

export class ZoneScopeError extends Error {
  constructor(message = 'The requested data is outside your assigned zone.') {
    super(message);
    this.name = 'ZoneScopeError';
  }
}

function readZoneSession(): StoredZoneSession | null {
  try {
    const raw = window.localStorage.getItem(AUTH_SESSION_KEY) ?? window.sessionStorage.getItem(AUTH_SESSION_KEY);
    if (!raw) return null;
    const session: unknown = JSON.parse(raw);
    if (
      typeof session === 'object' && session !== null &&
      'role' in session && session.role === 'zone' &&
      'zoneId' in session && typeof session.zoneId === 'string' && session.zoneId.length > 0
    ) {
      return { role: 'zone', zoneId: session.zoneId };
    }
  } catch {
    return null;
  }
  return null;
}

function toParams(config: InternalAxiosRequestConfig): URLSearchParams {
  const params = new URLSearchParams();
  if (config.params instanceof URLSearchParams) {
    config.params.forEach((value, key) => params.set(key, value));
  } else if (typeof config.params === 'object' && config.params !== null) {
    for (const [key, value] of Object.entries(config.params)) {
      if (value !== undefined && value !== null) params.set(key, String(value));
    }
  }
  return params;
}

function paramsToRecord(params: URLSearchParams): Record<string, string> {
  const record: Record<string, string> = {};
  params.forEach((value, key) => {
    record[key] = value;
  });
  return record;
}

function setZoneFilter(collection: string, zoneId: string, params: URLSearchParams): void {
  if (collection === 'zones') {
    params.set('id', zoneId);
  } else if (collection === 'consumptionSeries') {
    params.set('scope', 'zone');
    params.set('scopeId', zoneId);
  } else if (ZONE_ID_COLLECTIONS.has(collection)) {
    params.set('zoneId', zoneId);
  }
}

async function assertMeterBelongsToZone(
  config: InternalAxiosRequestConfig,
  meterId: string,
  zoneId: string,
): Promise<void> {
  const response = await axios.get<Array<{ id: string; zoneId?: string }>>('/meters', {
    baseURL: config.baseURL,
    timeout: config.timeout,
    signal: config.signal,
    params: { id: meterId, zoneId },
  });
  if (!response.data.some((meter) => meter.id === meterId && meter.zoneId === zoneId)) {
    throw new ZoneScopeError();
  }
}

export async function applyZoneApiScope(config: InternalAxiosRequestConfig): Promise<InternalAxiosRequestConfig> {
  const session = readZoneSession();
  if (!session) return config;

  const segments = (config.url ?? '').split(/[?#]/, 1)[0]?.split('/').filter(Boolean) ?? [];
  const [collection, resourceId] = segments;
  if (!collection) return config;

  if (collection === 'settings' && resourceId === 'enterprise' && config.method?.toLowerCase() === 'get') {
    return config;
  }

  const params = toParams(config);
  setZoneFilter(collection, session.zoneId, params);

  if (collection === 'readings' || collection === 'bills') {
    const meterId = params.get('meterId');
    if (meterId) {
      await assertMeterBelongsToZone(config, meterId, session.zoneId);
    } else {
      params.set('meterId', SCOPE_DENIED_METER_ID);
    }
  }

  if (resourceId && config.method?.toLowerCase() !== 'post') {
    const lookupParams = new URLSearchParams();
    lookupParams.set('id', resourceId);
    setZoneFilter(collection, session.zoneId, lookupParams);

    if (collection === 'readings' || collection === 'bills') {
      const detail = await axios.get<Array<{ id: string; meterId?: string }>>(`/${collection}`, {
        baseURL: config.baseURL,
        timeout: config.timeout,
        signal: config.signal,
        params: { id: resourceId },
      });
      const record = detail.data.find((item) => item.id === resourceId);
      if (!record?.meterId) throw new ZoneScopeError();
      await assertMeterBelongsToZone(config, record.meterId, session.zoneId);
    } else {
      const response = await axios.get<Array<{ id: string; zoneId?: string }>>(`/${collection}`, {
        baseURL: config.baseURL,
        timeout: config.timeout,
        signal: config.signal,
        params: paramsToRecord(lookupParams),
      });
      if (!response.data.some((record) => record.id === resourceId && (record.zoneId === session.zoneId || (collection === 'zones' && record.id === session.zoneId)))) {
        throw new ZoneScopeError();
      }
    }
  }

  config.params = paramsToRecord(params);

  if ((config.method === 'post' || config.method === 'put') && typeof config.data === 'object' && config.data !== null) {
    config.data = { ...config.data, zoneId: session.zoneId };
  } else if ((config.method === 'patch') && typeof config.data === 'object' && config.data !== null && 'zoneId' in config.data) {
    config.data = { ...config.data, zoneId: session.zoneId };
  }

  return config;
}
