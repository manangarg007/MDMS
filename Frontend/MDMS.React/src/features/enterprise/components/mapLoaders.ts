export interface MapPosition { lat: number; lng: number }
export interface MapListener { remove(): void }
export interface MapInstance { fitBounds(bounds: MapBounds): void }
export interface MapBounds { extend(position: MapPosition): void }
export interface MapMarker {
  addListener(event: 'click' | 'mouseover', listener: () => void): MapListener;
  setMap(map: MapInstance | null): void;
}
export interface GoogleMapsApi {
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

export function loadGoogleMaps(apiKey: string): Promise<GoogleMapsApi> {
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
