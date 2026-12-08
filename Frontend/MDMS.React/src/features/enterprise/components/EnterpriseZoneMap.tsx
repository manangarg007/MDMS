import { useEffect, useMemo, useRef, useState } from 'react';
import type { TFunction } from 'i18next';
import { useTranslation } from 'react-i18next';
import { getZoneMarkers, type ZoneMarkerDto } from '../../../services/api/zoneMarkersApi';

interface MapPosition { lat: number; lng: number }
interface MapListener { remove(): void }
interface MapInstance { fitBounds(bounds: MapBounds): void }
interface MapBounds { extend(position: MapPosition): void }
interface MapMarker {
  addListener(event: 'click' | 'mouseover', listener: () => void): MapListener;
  setMap(map: MapInstance | null): void;
}
interface GoogleMapsApi {
  maps: {
    Map: new (element: HTMLElement, options: {
      center: MapPosition; zoom: number; mapTypeControl: boolean;
      streetViewControl: boolean; fullscreenControl: boolean;
    }) => MapInstance;
    Marker: new (options: {
      map: MapInstance; position: MapPosition; title: string;
      icon: { path: string; fillColor: string; fillOpacity: number; strokeColor: string; strokeWeight: number; scale: number };
    }) => MapMarker;
    InfoWindow: new (options: { content: HTMLElement }) => { open(options: { map: MapInstance; anchor: MapMarker }): void };
    LatLngBounds: new () => MapBounds;
  };
}
export interface LeafletMarker {
  bindPopup(content: HTMLElement): LeafletMarker;
  on(event: 'click' | 'mouseover', listener: () => void): LeafletMarker;
  openPopup(): LeafletMarker;
  addTo(map: LeafletMap): LeafletMarker;
  setLatLng(position: [number, number]): LeafletMarker;
}
export interface LeafletMap {
  setView(center: [number, number], zoom: number): LeafletMap;
  fitBounds(bounds: [number, number][], options: { padding: [number, number] }): LeafletMap;
  on(event: 'click', listener: (event: { latlng: { lat: number; lng: number } }) => void): LeafletMap;
  invalidateSize(): LeafletMap;
  remove(): void;
}
export interface LeafletApi {
  map(element: HTMLElement): LeafletMap;
  tileLayer(url: string, options: { attribution: string; maxZoom: number }): { addTo(map: LeafletMap): void };
  marker(position: [number, number], options: { title: string; icon: unknown }): LeafletMarker;
  marker(position: [number, number], options?: { title?: string }): LeafletMarker;
  divIcon(options: { className: string; html: string; iconSize: [number, number]; iconAnchor: [number, number] }): unknown;
}

declare global {
  interface Window {
    google?: GoogleMapsApi;
    gm_authFailure?: () => void;
    __mdmsGoogleMapsReady?: () => void;
    L?: LeafletApi;
  }
}

let mapsApiPromise: Promise<GoogleMapsApi> | null = null;
let leafletApiPromise: Promise<LeafletApi> | null = null;

function loadGoogleMaps(apiKey: string): Promise<GoogleMapsApi> {
  if (window.google) return Promise.resolve(window.google);
  if (mapsApiPromise) return mapsApiPromise;

  mapsApiPromise = new Promise<GoogleMapsApi>((resolve, reject) => {
    const script = document.createElement('script');
    const timeout = window.setTimeout(() => reject(new Error('Google Maps did not finish loading.')), 12000);
    window.gm_authFailure = () => {
      window.clearTimeout(timeout);
      delete window.gm_authFailure;
      reject(new Error('Google Maps rejected the configured API key.'));
    };
    window.__mdmsGoogleMapsReady = () => {
      window.clearTimeout(timeout);
      delete window.__mdmsGoogleMapsReady;
      if (window.google) resolve(window.google);
      else reject(new Error('Google Maps loaded without exposing its map API.'));
    };
    script.src = `https://maps.googleapis.com/maps/api/js?key=${encodeURIComponent(apiKey)}&loading=async&callback=__mdmsGoogleMapsReady`;
    script.async = true;
    script.defer = true;
    script.dataset.mdmsGoogleMaps = 'true';
    script.onerror = () => {
      window.clearTimeout(timeout);
      delete window.__mdmsGoogleMapsReady;
      delete window.gm_authFailure;
      reject(new Error('Google Maps could not be loaded.'));
    };
    document.head.append(script);
  }).catch((error: unknown) => {
    mapsApiPromise = null;
    throw error;
  });
  return mapsApiPromise;
}

export function loadLeaflet(): Promise<LeafletApi> {
  if (window.L) return Promise.resolve(window.L);
  if (leafletApiPromise) return leafletApiPromise;
  leafletApiPromise = new Promise<LeafletApi>((resolve, reject) => {
    if (!document.querySelector('link[data-mdms-leaflet]')) {
      const stylesheet = document.createElement('link');
      stylesheet.rel = 'stylesheet';
      stylesheet.href = 'https://unpkg.com/leaflet@1.9.4/dist/leaflet.css';
      stylesheet.dataset.mdmsLeaflet = 'true';
      document.head.append(stylesheet);
    }
    const script = document.createElement('script');
    script.src = 'https://unpkg.com/leaflet@1.9.4/dist/leaflet.js';
    script.async = true;
    script.dataset.mdmsLeaflet = 'true';
    script.onload = () => window.L ? resolve(window.L) : reject(new Error('Leaflet did not initialize.'));
    script.onerror = () => reject(new Error('The OpenStreetMap fallback could not be loaded.'));
    document.head.append(script);
  }).catch((error: unknown) => {
    leafletApiPromise = null;
    throw error;
  });
  return leafletApiPromise;
}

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

export function EnterpriseZoneMap() {
  const { t } = useTranslation();
  const mapElement = useRef<HTMLDivElement>(null);
  const apiKey = import.meta.env.VITE_GOOGLE_MAPS_API_KEY?.trim();
  const [zones, setZones] = useState<ZoneMarkerDto[]>([]);
  const [markersLoading, setMarkersLoading] = useState(true);
  const [markersError, setMarkersError] = useState<string | null>(null);
  const [mapsApi, setMapsApi] = useState<GoogleMapsApi | null>(null);
  const [loadError, setLoadError] = useState<'auth' | 'load' | null>(apiKey ? null : 'load');
  const [retryCount, setRetryCount] = useState(0);
  const [leafletApi, setLeafletApi] = useState<LeafletApi | null>(null);
  const [fallbackError, setFallbackError] = useState<string | null>(null);
  const locatedZones = useMemo(() => zones.filter(isLocated), [zones]);
  const useFallback = loadError !== null;
  const mapsLoading = Boolean(apiKey) && !mapsApi && loadError === null;

  function retryMap() {
    setMarkersLoading(true);
    setMarkersError(null);
    setFallbackError(null);
    setLeafletApi(null);
    setMapsApi(null);
    setLoadError(apiKey ? null : 'load');
    setRetryCount((count) => count + 1);
  }

  useEffect(() => {
    const controller = new AbortController();
    void getZoneMarkers(controller.signal)
      .then(setZones)
      .catch((error: unknown) => {
        if (!controller.signal.aborted) setMarkersError(error instanceof Error ? error.message : 'Unable to load zone markers.');
      })
      .finally(() => { if (!controller.signal.aborted) setMarkersLoading(false); });
    return () => controller.abort();
  }, [retryCount]);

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
      html: '<span aria-hidden="true" style="display:block;width:18px;height:18px;border:3px solid white;border-radius:50% 50% 50% 0;background:#dc2626;transform:rotate(-45deg);box-shadow:0 1px 4px #333"></span>',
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
    </div>
  );
}
