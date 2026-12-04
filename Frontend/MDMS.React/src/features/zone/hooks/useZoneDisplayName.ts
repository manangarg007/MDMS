import { useEffect, useState } from 'react';
import { getZoneById } from '../../../services/api/zonesApi';

export function useZoneDisplayName(zoneId?: string, knownName?: string): string | undefined {
  const name = knownName?.trim();
  const [resolved, setResolved] = useState<{ id: string; name: string }>();

  useEffect(() => {
    if (name || !zoneId) return;
    const controller = new AbortController();
    void getZoneById(zoneId, controller.signal)
      .then((zone) => {
        const zoneName = zone?.name.trim();
        if (!controller.signal.aborted && zoneName) {
          setResolved({ id: zoneId, name: zoneName });
        }
      })
      .catch(() => {
        // The page can still render its zone label without the lookup.
      });

    return () => controller.abort();
  }, [name, zoneId]);

  return name || (resolved?.id === zoneId ? resolved?.name : undefined);
}
