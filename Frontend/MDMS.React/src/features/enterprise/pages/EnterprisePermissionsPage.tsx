import { useMemo, useState } from 'react';
import { PageHeader, useToast } from '../../../shared/components';
import {
  loadPermissionsMatrix,
  PERMISSION_DEFINITIONS,
  resetPermissionsMatrix,
  savePermissionsMatrix,
  type PermissionKey,
  type PermissionsMatrix,
} from '../../../shared/permissions/permissionsMatrix';
import type { UserRole } from '../../../shared/types';

const ROLE_COLUMNS: { role: UserRole; label: string }[] = [
  { role: 'end-user', label: 'End-user' },
  { role: 'zone', label: 'Zone Admin' },
  { role: 'enterprise', label: 'Enterprise Admin' },
];

export default function EnterprisePermissionsPage() {
  const { showToast } = useToast();
  const [savedMatrix, setSavedMatrix] = useState<PermissionsMatrix>(() => loadPermissionsMatrix());
  const [draftMatrix, setDraftMatrix] = useState<PermissionsMatrix>(() => loadPermissionsMatrix());

  const hasChanges = useMemo(
    () => JSON.stringify(draftMatrix) !== JSON.stringify(savedMatrix),
    [draftMatrix, savedMatrix],
  );

  function togglePermission(role: UserRole, key: PermissionKey, locked?: boolean) {
    if (role === 'enterprise' && locked) return;
    setDraftMatrix((prev) => ({
      ...prev,
      [role]: {
        ...prev[role],
        [key]: !prev[role][key],
      },
    }));
  }

  function handleSave() {
    const next = savePermissionsMatrix(draftMatrix);
    setSavedMatrix(next);
    setDraftMatrix(next);
    showToast({ type: 'success', message: 'Role permissions matrix updated.' });
  }

  function handleReset() {
    const defaults = resetPermissionsMatrix();
    setSavedMatrix(defaults);
    setDraftMatrix(defaults);
    showToast({ type: 'info', message: 'Role permissions reset to defaults.' });
  }

  return (
    <section className="space-y-6">
      <PageHeader
        title="Permissions Matrix"
        subtitle="Grant or deny role-level access across dashboards, operations, billing, and governance screens."
        actions={(
          <div className="flex flex-wrap items-center gap-2">
            <button
              type="button"
              onClick={handleReset}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3.5 py-2 text-sm font-medium text-[var(--text-primary)] transition hover:bg-[var(--bg-subtle)]"
            >
              Reset to Defaults
            </button>
            <button
              type="button"
              onClick={handleSave}
              disabled={!hasChanges}
              className="rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-white transition hover:bg-[var(--accent-hover)] disabled:cursor-not-allowed disabled:opacity-50"
            >
              Save Permissions
            </button>
          </div>
        )}
      />

      <div className="overflow-hidden rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] shadow-[var(--shadow-sm)]">
        <div className="overflow-x-auto">
          <table className="min-w-full divide-y divide-[var(--border-subtle)] text-left text-sm">
            <thead className="bg-[var(--bg-subtle)] text-xs font-semibold uppercase tracking-wide text-[var(--text-secondary)]">
              <tr>
                <th className="px-4 py-3">Permission</th>
                <th className="px-4 py-3">Category</th>
                {ROLE_COLUMNS.map((col) => (
                  <th key={col.role} className="px-4 py-3 text-center">
                    {col.label}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody className="divide-y divide-[var(--border-subtle)]">
              {PERMISSION_DEFINITIONS.map((def) => (
                <tr key={def.key} className="hover:bg-[var(--bg-card-hover)]">
                  <td className="px-4 py-3">
                    <p className="font-medium text-[var(--text-primary)]">{def.label}</p>
                    <p className="text-xs text-[var(--text-muted)]">{def.description}</p>
                  </td>
                  <td className="px-4 py-3">
                    <span className="inline-flex rounded-full bg-[var(--bg-subtle)] px-2.5 py-0.5 text-xs font-medium text-[var(--text-secondary)]">
                      {def.category}
                    </span>
                  </td>
                  {ROLE_COLUMNS.map((col) => {
                    const isLocked = col.role === 'enterprise' && Boolean(def.lockedForEnterprise);
                    const checked = Boolean(draftMatrix[col.role]?.[def.key]);
                    return (
                      <td key={col.role} className="px-4 py-3 text-center">
                        <input
                          type="checkbox"
                          checked={checked}
                          disabled={isLocked}
                          onChange={() => togglePermission(col.role, def.key, def.lockedForEnterprise)}
                          aria-label={`${def.label} for ${col.label}`}
                          className="h-4 w-4 cursor-pointer rounded border-[var(--border-default)] text-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)] disabled:cursor-not-allowed disabled:opacity-60"
                        />
                      </td>
                    );
                  })}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </section>
  );
}
