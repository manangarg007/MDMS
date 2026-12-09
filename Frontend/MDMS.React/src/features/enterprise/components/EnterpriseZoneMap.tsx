import { memo, useCallback, useEffect, useMemo, useRef, useState } from 'react';
import type { TFunction } from 'i18next';
import { useTranslation } from 'react-i18next';
import { getZoneMarkers, type ZoneMarkerDto } from '../../../services/api/zoneMarkersApi';
import { usePolling } from '../../../shared/hooks/usePolling';
import {
  loadGoogleMaps,
  loadLeaflet,
  type GoogleMapsApi,
  type LeafletApi,
  type MapListener,
  type MapMarker,
} from './mapLoaders';

function createInfoContent(zone: ZoneMarkerDto, translate: TFunction): HTMLElement {
  const content = document.createElement('div');
  // Google Maps and Leaflet render these elements outside React's themed
  // component tree, so explicitly use readable colors in both app themes.
  content.className = 'space-y-1 p-1 text-sm';
  content.style.color = '#0f172a';
  content.style.backgroundColor = '#ffffff';
  content.style.colorScheme = 'light';
  const heading = document.createElement('strong');
  heading.textContent = translate('map.zoneHeading', { name: zone.name });
  content.append(heading);
  for (const detail of [
    translate('map.userCount', { count: zone.customerCount }),
    translate('map.monthlyConsumption', { value: zone.monthlyConsumptionKwh }),
    translate('map.criticalAlertCount', { count: zone.criticalAlertCount }),
    ...(zone.topCriticalAlertRules?.length
      ? [translate('map.topCriticalRules', { rules: zone.topCriticalAlertRules.join(', ') })]
      : []),
  ]) {
    const line = document.createElement('div');
    line.textContent = detail;
    content.append(line);
  }
  return content;
}

function isLocated(zone: ZoneMarkerDto): zone is ZoneMarkerDto & { latitude: number; longitude: number } {
  return typeof zone.latitude === 'number' && Number.isFinite(zone.latitude)
    && typeof zone.longitude === 'number' && Number.isFinite(zone.longitude);
}

function MapStatus({ children }: { children: React.ReactNode }) {
  return <div role="status" className="flex min-h-24 items-center justify-center rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] p-6 text-sm text-[var(--text-secondary)]">{children}</div>;
}

export const EnterpriseZoneMap = memo(function EnterpriseZoneMap() {
  const { t } = useTranslation();
  const mapElement = useRef<HTMLDivElement>(null);
  const apiKey = import.meta.env.VITE_GOOGLE_MAPS_API_KEY?.trim();
  const [mapsApi, setMapsApi] = useState<GoogleMapsApi | null>(null);
  const [loadError, setLoadError] = useState<'auth' | 'load' | null>(apiKey ? null : 'load');
  const [retryCount, setRetryCount] = useState(0);
  const [leafletApi, setLeafletApi] = useState<LeafletApi | null>(null);
  const [fallbackError, setFallbackError] = useState<string | null>(null);
  const useFallback = loadError !== null;
  const mapsLoading = Boolean(apiKey) && !mapsApi && loadError === null;
  const loadMarkers = useCallback((signal: AbortSignal) => getZoneMarkers(signal), []);
  const markerRequest = usePolling(loadMarkers, 10_000, `zone-markers-${retryCount}`);
  const zones = useMemo(() => markerRequest.data ?? [], [markerRequest.data]);
  const locatedZones = useMemo(() => zones.filter(isLocated), [zones]);
  const markersLoading = markerRequest.loading && !markerRequest.data;
  const markersError = markerRequest.error?.message ?? null;

  function retryMap() {
    setFallbackError(null);
    setLeafletApi(null);
    setMapsApi(null);
    setLoadError(apiKey ? null : 'load');
    setRetryCount((count) => count + 1);
  }

  useEffect(() => {
    if (!apiKey) return;
    let active = true;
    void loadGoogleMaps(apiKey).then((api) => {
      if (active) { setMapsApi(api); setLoadError(null); }
    }).catch((error: unknown) => {
      if (active) {
        setLoadError(error instanceof Error && error.message.includes('rejected') ? 'auth' : 'load');
      }
    });
    return () => { active = false; };
  }, [apiKey, retryCount]);

  useEffect(() => {
    if (!useFallback) return;
    let active = true;
    void loadLeaflet().then((api) => {
      if (active) { setLeafletApi(api); setFallbackError(null); }
    }).catch((error: unknown) => {
      if (active) setFallbackError(error instanceof Error ? error.message : 'Unable to load the OpenStreetMap fallback.');
    });
    return () => { active = false; };
  }, [retryCount, useFallback]);

  useEffect(() => {
    const element = mapElement.current;
    if (!mapsApi || useFallback || !element || locatedZones.length === 0) return;
    const first = locatedZones[0];
    const map = new mapsApi.maps.Map(element, {
      center: { lat: first.latitude, lng: first.longitude }, zoom: 8,
      mapTypeControl: false, streetViewControl: false, fullscreenControl: true,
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
        map, position, title: zone.name,
        icon: { path: 'M 0,0 C -2,-4 -7,-8 -7,-12 A 7,7 0 1,1 7,-12 C 7,-8 2,-4 0,0 Z',
          fillColor: '#dc2626', fillOpacity: 1, strokeColor: '#ffffff', strokeWeight: 2, scale: 1.4 },
      });
      const open = () => { infoContent.replaceChildren(createInfoContent(zone, t)); infoWindow.open({ map, anchor: marker }); };
      listeners.push(marker.addListener('click', open), marker.addListener('mouseover', open));
      markers.push(marker);
    }
    if (locatedZones.length > 1) map.fitBounds(bounds);
    return () => {
      listeners.forEach((listener) => listener.remove());
      markers.forEach((marker) => marker.setMap(null));
      element.replaceChildren();
    };
  }, [locatedZones, mapsApi, t, useFallback]);

  useEffect(() => {
    const element = mapElement.current;
    if (!useFallback || !leafletApi || !element || locatedZones.length === 0) return;
    const points = locatedZones.map((zone): [number, number] => [zone.latitude, zone.longitude]);
    const map = leafletApi.map(element).setView(points[0], 8);
    leafletApi.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom: 19, attribution: '&copy; OpenStreetMap contributors',
    }).addTo(map);
    const icon = leafletApi.divIcon({
      className: 'mdms-zone-marker',
      html: '<span aria-hidden="true" style="display:block;width:18px;height:18px;border:3px solid white;border-radius:var(--radius-pill) var(--radius-pill) var(--radius-pill) 0;background:#dc2626;transform:rotate(-45deg);box-shadow:0 1px 4px #333"></span>',
      iconSize: [22, 22], iconAnchor: [11, 11],
    });
    for (const zone of locatedZones) {
      const marker = leafletApi.marker([zone.latitude, zone.longitude], { title: zone.name, icon });
      marker.bindPopup(createInfoContent(zone, t))
        .on('mouseover', () => marker.openPopup())
        .on('click', () => marker.openPopup())
        .addTo(map);
    }
    if (points.length > 1) map.fitBounds(points, { padding: [24, 24] });
    return () => map.remove();
  }, [locatedZones, leafletApi, t, useFallback]);

  if (markersError) return <MapStatus>{markersError}</MapStatus>;
  if (markersLoading) return <MapStatus>{t('map.loadingMap')}</MapStatus>;
  if (locatedZones.length === 0) return <MapStatus>{t('map.noCoordinates')}</MapStatus>;
  if (useFallback && fallbackError) {
    return <MapStatus><span>{t('map.loadFailed')} {fallbackError} <button className="ml-2 font-medium text-[var(--accent-text)] hover:underline" type="button" onClick={retryMap}>{t('actions.retry')}</button></span></MapStatus>;
  }
  if (mapsLoading || (useFallback && !leafletApi) || (!useFallback && !mapsApi)) return <MapStatus>{t('map.loadingMap')}</MapStatus>;

  return (
    <div className="space-y-3">
      {useFallback && <p className="text-sm text-[var(--text-secondary)]" role="status">{t(loadError === 'auth' ? 'map.authFailed' : 'map.loadFailed')}</p>}
      {locatedZones.length < zones.length && <p className="text-sm text-[var(--text-secondary)]" role="status">{t('map.zonesWithoutCoordinates', { count: zones.length - locatedZones.length })}</p>}
      <div ref={mapElement} role="region" aria-label={t('map.ariaLabel')} className="h-[420px] w-full overflow-hidden rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)]" style={{ colorScheme: 'light' }} />
      <ul aria-label="Zone critical alert summaries" className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
        {locatedZones.map((zone) => (
          <li key={zone.id}>
            <div
              className="w-full rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-card)] p-3 text-left text-sm transition hover:bg-[var(--bg-card-hover)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--focus-ring)]"
              role="group"
              tabIndex={0}
              aria-label={`${zone.name}: ${zone.criticalAlertCount} non-resolved critical alerts`}
            >
              <span className="font-semibold text-[var(--text-primary)]">{zone.name}</span>
              <span className="mt-1 block text-xs text-[var(--text-secondary)]">{t('map.criticalAlertCount', { count: zone.criticalAlertCount })}</span>
              {zone.topCriticalAlertRules?.length ? <span className="mt-1 block text-xs text-[var(--text-muted)]">{t('map.topCriticalRules', { rules: zone.topCriticalAlertRules.join(', ') })}</span> : null}
            </div>
          </li>
        ))}
      </ul>
    </div>
  );
});
