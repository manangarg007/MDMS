import { useEffect, useMemo, useRef, useState } from 'react';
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
      reject(new Error('Google Maps could not be loaded. Check the API key and network connection.'));
    };
    document.head.append(script);
  }).catch((error: unknown) => {
    mapsApiPromise = null;
    throw error;
  });

  return mapsApiPromise;
}

function createInfoContent(zone: ZoneMarkerDto): HTMLElement {
  const content = document.createElement('div');
  content.className = 'space-y-1 p-1 text-sm';

  const heading = document.createElement('strong');
  heading.textContent = `${zone.name} (${zone.id})`;
  content.append(heading);

  for (const detail of [
    `${zone.customerCount} users`,
    `${new Intl.NumberFormat('en-IN', { maximumFractionDigits: 1 }).format(zone.monthlyConsumptionKwh)} kWh this month`,
    `${zone.criticalAlertCount} critical alerts`,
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
    && typeof zone.longitude === 'number'
    && Number.isFinite(zone.longitude);
}

export function EnterpriseZoneMap() {
  const mapElement = useRef<HTMLDivElement>(null);
  const [zones, setZones] = useState<ZoneMarkerDto[]>([]);
  const [markersLoading, setMarkersLoading] = useState(true);
  const [markersError, setMarkersError] = useState<string | null>(null);
  const [mapsApi, setMapsApi] = useState<GoogleMapsApi | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const apiKey = import.meta.env.VITE_GOOGLE_MAPS_API_KEY?.trim();
  const locatedZones = useMemo(() => zones.filter(isLocated), [zones]);

  useEffect(() => {
    const controller = new AbortController();
    void getZoneMarkers(controller.signal)
      .then((markers) => setZones(markers))
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        setMarkersError(error instanceof Error ? error.message : 'Unable to load zone markers.');
      })
      .finally(() => {
        if (!controller.signal.aborted) setMarkersLoading(false);
      });

    return () => controller.abort();
  }, []);

  useEffect(() => {
    let active = true;
    if (!apiKey) {
      return () => { active = false; };
    }

    void loadGoogleMaps(apiKey)
      .then((api) => {
        if (active) setMapsApi(api);
      })
      .catch((error: unknown) => {
        if (active) {
          setLoadError(error instanceof Error ? error.message : 'Unable to load Google Maps.');
        }
      });

    return () => { active = false; };
  }, [apiKey]);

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
        infoContent.replaceChildren(createInfoContent(zone));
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
  }, [locatedZones, mapsApi]);

  const visibleLoadError = markersError ?? loadError
    ?? (!apiKey ? 'Add VITE_GOOGLE_MAPS_API_KEY to your local .env file to load the enterprise map.' : null);

  if (visibleLoadError) {
    return (
      <div role="status" className="rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] p-6 text-sm text-[var(--text-secondary)]">
        {visibleLoadError}
      </div>
    );
  }

  if (markersLoading) {
    return (
      <div role="status" className="flex h-[420px] items-center justify-center rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] text-sm text-[var(--text-secondary)]">
        Loading zone markers...
      </div>
    );
  }

  if (locatedZones.length === 0) {
    return (
      <div role="status" className="rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] p-6 text-sm text-[var(--text-secondary)]">
        Zone coordinates are not available yet.
      </div>
    );
  }

  if (!mapsApi) {
    return (
      <div role="status" className="flex h-[420px] items-center justify-center rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] text-sm text-[var(--text-secondary)]">
        Loading the enterprise zone map...
      </div>
    );
  }

  return (
    <div
      ref={mapElement}
      role="region"
      aria-label="Enterprise map of zones"
      className="h-[420px] w-full overflow-hidden rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)]"
    />
  );
}
