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
    L?: LeafletApi;
  }
}

let leafletApiPromise: Promise<LeafletApi> | null = null;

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

