import { useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import type { TFunction } from 'i18next';
import { useTranslation } from 'react-i18next';
import { getZoneMarkers, type ZoneMarkerDto } from '../../../services/api/zoneMarkersApi';

interface MapPosition {
  lat: number;
  lng: number;
}

interface MapListener {
  remove(): void;
}

interface MapMarker {
  addListener(event: 'click' | 'mouseover', listener: () => void): MapListener;
  setMap(map: MapInstance | null): void;
}

interface MapInfoWindow {
  open(options: { map: MapInstance; anchor: MapMarker }): void;
}

interface MapInstance {
  fitBounds(bounds: MapBounds): void;
}

interface MapBounds {
  extend(position: MapPosition): void;
}

interface GoogleMapsApi {
  maps: {
    Map: new (element: HTMLElement, options: {
      center: MapPosition;
      zoom: number;
      mapTypeControl: boolean;
      streetViewControl: boolean;
      fullscreenControl: boolean;
    }) => MapInstance;
    Marker: new (options: {
      map: MapInstance;
      position: MapPosition;
      title: string;
      icon: {
        path: string;
        fillColor: string;
        fillOpacity: number;
        strokeColor: string;
        strokeWeight: number;
        scale: number;
      };
    }) => MapMarker;
    InfoWindow: new (options: { content: HTMLElement }) => MapInfoWindow;
    LatLngBounds: new () => MapBounds;
  };
}

declare global {
  interface Window {
    google?: GoogleMapsApi;
    gm_authFailure?: () => void;
    __mdmsGoogleMapsReady?: () => void;
  }
}

let mapsApiPromise: Promise<GoogleMapsApi> | null = null;

function loadGoogleMaps(apiKey: string): Promise<GoogleMapsApi> {
  if (window.google) return Promise.resolve(window.google);
  if (mapsApiPromise) return mapsApiPromise;

  mapsApiPromise = new Promise<GoogleMapsApi>((resolve, reject) => {
    const script = document.createElement('script');
    window.__mdmsGoogleMapsReady = () => {
      const api = window.google;
      delete window.__mdmsGoogleMapsReady;
      if (api) resolve(api);
      else reject(new Error('Google Maps loaded without exposing its map API.'));
    };
    script.src = `https://maps.googleapis.com/maps/api/js?key=${encodeURIComponent(apiKey)}&loading=async&callback=__mdmsGoogleMapsReady`;
    script.async = true;
    script.defer = true;
    script.dataset.mdmsGoogleMaps = 'true';
    script.onerror = () => {
      delete window.__mdmsGoogleMapsReady;
      script.remove();
      reject(new Error('Google Maps could not be loaded.'));
    };
    document.head.append(script);
  }).catch((error: unknown) => {
    mapsApiPromise = null;
    throw error;
  });

  return mapsApiPromise;
}

function createInfoContent(
  zone: ZoneMarkerDto,
  translate: TFunction,
  locale: string,
): HTMLElement {
  const content = document.createElement('div');
  content.className = 'space-y-1 p-1 text-sm';

  const heading = document.createElement('strong');
  heading.textContent = translate('map.zoneHeading', { name: zone.name });
  content.append(heading);

  const consumption = new Intl.NumberFormat(locale, { maximumFractionDigits: 1 })
    .format(zone.monthlyConsumptionKwh);
  for (const detail of [
    translate('map.userCount', { count: zone.customerCount }),
    translate('map.monthlyConsumption', { value: consumption }),
    translate('map.criticalAlertCount', { count: zone.criticalAlertCount }),
  ]) {
    const line = document.createElement('div');
    line.textContent = detail;
    content.append(line);
  }

  return content;
}

function isLocated(zone: ZoneMarkerDto): zone is ZoneMarkerDto & {
  latitude: number;
  longitude: number;
} {
  return typeof zone.latitude === 'number'
    && Number.isFinite(zone.latitude)
    && zone.latitude >= -90
    && zone.latitude <= 90
    && typeof zone.longitude === 'number'
    && Number.isFinite(zone.longitude)
    && zone.longitude >= -180
    && zone.longitude <= 180;
}

function MapStatus({ children }: { children: ReactNode }) {
  return (
    <div role="status" aria-live="polite" className="rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] p-6 text-sm text-[var(--text-secondary)]">
      {children}
    </div>
  );
}

export function EnterpriseZoneMap() {
  const { t, i18n } = useTranslation();
  const mapElement = useRef<HTMLDivElement>(null);
  const apiKey = import.meta.env.VITE_GOOGLE_MAPS_API_KEY?.trim();
  const [zones, setZones] = useState<ZoneMarkerDto[]>([]);
  const [markersLoading, setMarkersLoading] = useState(Boolean(apiKey));
  const [markersError, setMarkersError] = useState(false);
  const [mapsApi, setMapsApi] = useState<GoogleMapsApi | null>(null);
  const [mapsLoading, setMapsLoading] = useState(Boolean(apiKey));
  const [loadError, setLoadError] = useState<'auth' | 'load' | null>(null);
  const [retryCount, setRetryCount] = useState(0);
  const locatedZones = useMemo(() => zones.filter(isLocated), [zones]);

  useEffect(() => {
    if (!apiKey) return;

    const controller = new AbortController();

    void getZoneMarkers(controller.signal)
      .then((markers) => setZones(markers))
      .catch(() => {
        if (!controller.signal.aborted) setMarkersError(true);
      })
      .finally(() => {
        if (!controller.signal.aborted) setMarkersLoading(false);
      });

    return () => controller.abort();
  }, [apiKey, retryCount]);

  useEffect(() => {
    let active = true;
    if (!apiKey) return () => { active = false; };

    const previousAuthFailure = window.gm_authFailure;
    const handleAuthFailure = () => {
      previousAuthFailure?.();
      if (active) {
        setLoadError('auth');
        setMapsLoading(false);
      }
    };
    window.gm_authFailure = handleAuthFailure;

    void loadGoogleMaps(apiKey)
      .then((api) => {
        if (active) {
          setMapsApi(api);
          setMapsLoading(false);
        }
      })
      .catch(() => {
        if (active) {
          setLoadError('load');
          setMapsLoading(false);
        }
      });

    return () => {
      active = false;
      if (window.gm_authFailure === handleAuthFailure) {
        if (previousAuthFailure) window.gm_authFailure = previousAuthFailure;
        else delete window.gm_authFailure;
      }
    };
  }, [apiKey, retryCount, t]);

  useEffect(() => {
    if (!mapsApi || !mapElement.current || locatedZones.length === 0) return;

    const firstZone = locatedZones[0];
    const map = new mapsApi.maps.Map(mapElement.current, {
      center: { lat: firstZone.latitude, lng: firstZone.longitude },
      zoom: 8,
      mapTypeControl: false,
      streetViewControl: false,
      fullscreenControl: true,
    });
    const bounds = new mapsApi.maps.LatLngBounds();
    const infoContent = document.createElement('div');
    const infoWindow = new mapsApi.maps.InfoWindow({ content: infoContent });
    const listeners: MapListener[] = [];
    const markers: MapMarker[] = [];

    for (const zone of locatedZones) {
      const position = { lat: zone.latitude, lng: zone.longitude };
      bounds.extend(position);
      const marker = new mapsApi.maps.Marker({
        map,
        position,
        title: zone.name,
        icon: {
          path: 'M 0,0 C -2,-4 -7,-8 -7,-12 A 7,7 0 1,1 7,-12 C 7,-8 2,-4 0,0 Z',
          fillColor: '#dc2626',
          fillOpacity: 1,
          strokeColor: '#ffffff',
          strokeWeight: 2,
          scale: 1.4,
        },
      });
      const openInfoWindow = () => {
        infoContent.replaceChildren(createInfoContent(zone, t, i18n.resolvedLanguage ?? i18n.language));
        infoWindow.open({ map, anchor: marker });
      };
      listeners.push(
        marker.addListener('click', openInfoWindow),
        marker.addListener('mouseover', openInfoWindow),
      );
      markers.push(marker);
    }

    if (locatedZones.length > 1) map.fitBounds(bounds);
    return () => {
      for (const listener of listeners) listener.remove();
      for (const marker of markers) marker.setMap(null);
    };
  }, [i18n.language, i18n.resolvedLanguage, locatedZones, mapsApi, t]);

  const retry = () => {
    setMarkersLoading(true);
    setMarkersError(false);
    setMapsLoading(true);
    setLoadError(null);
    setRetryCount((count) => count + 1);
  };

  if (!apiKey) {
    return <MapStatus>{t('map.missingKey')}</MapStatus>;
  }

  if (markersError) {
    return (
      <MapStatus>
        <div className="flex flex-wrap items-center justify-between gap-3">
          <span>{t('map.markersLoadFailed')}</span>
          <button className="font-medium text-[var(--accent-text)] hover:underline" type="button" onClick={retry}>
            {t('actions.retry')}
          </button>
        </div>
      </MapStatus>
    );
  }

  if (markersLoading) {
    return <MapStatus>{t('map.loadingMarkers')}</MapStatus>;
  }

  if (zones.length === 0) {
    return <MapStatus>{t('map.noZones')}</MapStatus>;
  }

  if (locatedZones.length === 0) {
    return <MapStatus>{t('map.noCoordinates')}</MapStatus>;
  }

  if (loadError) {
    return (
      <MapStatus>
        <div className="flex flex-wrap items-center justify-between gap-3">
          <span>{t(loadError === 'auth' ? 'map.authFailed' : 'map.loadFailed')}</span>
          {loadError !== 'auth' && (
            <button className="font-medium text-[var(--accent-text)] hover:underline" type="button" onClick={retry}>
              {t('actions.retry')}
            </button>
          )}
        </div>
      </MapStatus>
    );
  }

  if (mapsLoading || !mapsApi) {
    return <MapStatus>{t('map.loadingMap')}</MapStatus>;
  }

  return (
    <div className="space-y-3">
      {locatedZones.length < zones.length && (
        <p className="text-sm text-[var(--text-secondary)]" role="status">
          {t('map.zonesWithoutCoordinates', { count: zones.length - locatedZones.length })}
        </p>
      )}
      <div
        ref={mapElement}
        role="region"
        aria-label={t('map.ariaLabel')}
        className="h-[420px] w-full overflow-hidden rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)]"
      />
    </div>
  );
}
