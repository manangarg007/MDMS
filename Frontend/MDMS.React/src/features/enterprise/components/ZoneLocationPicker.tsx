import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { loadLeaflet, type LeafletApi, type LeafletMap, type LeafletMarker } from './mapLoaders';

interface ZoneLocationPickerProps {
  latitude: string;
  longitude: string;
  onChange: (latitude: string, longitude: string) => void;
}

export function ZoneLocationPicker({ latitude, longitude, onChange }: ZoneLocationPickerProps) {
  const { t } = useTranslation();
  const elementRef = useRef<HTMLDivElement>(null);
  const mapRef = useRef<LeafletMap | null>(null);
  const markerRef = useRef<LeafletMarker | null>(null);
  const onChangeRef = useRef(onChange);
  const initialCoordsRef = useRef({ latitude, longitude });
  const tRef = useRef(t);
  const syncSelectionRef = useRef<((lat: string, lng: string) => void) | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => { onChangeRef.current = onChange; }, [onChange]);
  useEffect(() => { tRef.current = t; }, [t]);

  useEffect(() => {
    syncSelectionRef.current?.(latitude, longitude);
  }, [latitude, longitude]);

  useEffect(() => {
    const element = elementRef.current;
    if (!element) return;
    let cancelled = false;
    let map: LeafletMap | null = null;

    void loadLeaflet().then((leaflet: LeafletApi) => {
      if (cancelled) return;
      const { latitude: initialLat, longitude: initialLng } = initialCoordsRef.current;
      const parsedLat = Number(initialLat);
      const parsedLng = Number(initialLng);
      const hasPosition = initialLat.trim() !== '' && initialLng.trim() !== ''
        && Number.isFinite(parsedLat) && Number.isFinite(parsedLng);
      const position: [number, number] = hasPosition ? [parsedLat, parsedLng] : [12.9716, 77.5946];
      map = leaflet.map(element).setView(position, hasPosition ? 14 : 11);
      mapRef.current = map;
      leaflet.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
        maxZoom: 19,
        attribution: '&copy; OpenStreetMap contributors',
      }).addTo(map);

      const pinIcon = leaflet.divIcon({
        className: 'mdms-zone-picker-marker',
        html: '<span aria-hidden="true" style="display:block;width:18px;height:18px;border:3px solid white;border-radius:50%;background:#f97316;box-shadow:0 1px 5px #333"></span>',
        iconSize: [24, 24],
        iconAnchor: [12, 12],
      });
      if (hasPosition) markerRef.current = leaflet.marker(position, { title: tRef.current('map.selectedLocation'), icon: pinIcon }).addTo(map);

      syncSelectionRef.current = (latValue, lngValue) => {
        const lat = Number(latValue);
        const lng = Number(lngValue);
        if (latValue.trim() === '' || lngValue.trim() === '' || !Number.isFinite(lat) || !Number.isFinite(lng)
          || lat < -90 || lat > 90 || lng < -180 || lng > 180) return;
        const next: [number, number] = [lat, lng];
        if (markerRef.current) markerRef.current.setLatLng(next);
        else markerRef.current = leaflet.marker(next, { title: tRef.current('map.selectedLocation'), icon: pinIcon }).addTo(map!);
        map?.setView(next, 14);
      };

      map.on('click', (event) => {
        const lat = event.latlng.lat.toFixed(6);
        const lng = event.latlng.lng.toFixed(6);
        const selected: [number, number] = [Number(lat), Number(lng)];
        onChangeRef.current(lat, lng);
        if (markerRef.current) markerRef.current.setLatLng(selected);
        else markerRef.current = leaflet.marker(selected, { title: tRef.current('map.selectedLocation'), icon: pinIcon }).addTo(map!);
      });
      window.requestAnimationFrame(() => map?.invalidateSize());
    }).catch((reason: unknown) => {
      if (!cancelled) setError(reason instanceof Error ? reason.message : tRef.current('map.pickerLoadFailed'));
    });

    return () => {
      cancelled = true;
      map?.remove();
      mapRef.current = null;
      markerRef.current = null;
      syncSelectionRef.current = null;
    };
  }, []);

  return (
    <div className="space-y-2">
      <p className="text-sm text-[var(--text-muted)]" role="status">
        {error ?? (latitude && longitude ? t('map.locationSelected') : t('map.clickToSelectLocation'))}
      </p>
      <div
        ref={elementRef}
        role="application"
        aria-label={t('map.selectLocation')}
        className="h-72 w-full overflow-hidden rounded-lg border border-[var(--border-default)] bg-[var(--bg-subtle)]"
      />
      <div className="flex flex-wrap gap-x-6 gap-y-1 text-xs text-[var(--text-muted)]" aria-live="polite">
        <span>{t('forms.latitude')}: {latitude || '—'}</span>
        <span>{t('forms.longitude')}: {longitude || '—'}</span>
      </div>
      {(latitude === '') !== (longitude === '') ? (
        <span className="text-xs text-[var(--status-danger)]">{t('map.selectBothCoordinates')}</span>
      ) : null}
    </div>
  );
}
