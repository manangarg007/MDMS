import { useEffect, useId, useRef, useState } from 'react';
import Papa from 'papaparse';
import type { CsvImportValidationError, CsvImportValidationResult } from '../../services/api/contracts';
import { downloadCsv, toCsv } from '../utils/csv';
import { Modal } from './Modal';

type CsvRow<K extends string> = Partial<Record<K, string>>;

interface CsvImportDialogProps<K extends string> {
  title: string;
  templateFilename: string;
  description: string;
  columns: readonly K[];
  validate: (rows: readonly CsvRow<K>[], signal: AbortSignal) => Promise<CsvImportValidationResult>;
  onClose: () => void;
}

interface CsvPreview<K extends string> {
  fileName: string;
  rows: readonly CsvRow<K>[];
  errors: readonly CsvImportValidationError[];
  phase: 'loading' | 'complete' | 'failed';
  message?: string;
}

const BUTTON_CLASS = 'rounded-lg border border-[var(--border-subtle)] px-3 py-2 text-sm font-semibold';

function parseCsv<K extends string>(source: string, columns: readonly K[]) {
  const result = Papa.parse<string[]>(source, { delimiter: ',', skipEmptyLines: 'greedy' });
  const errors: CsvImportValidationError[] = result.errors.map((error) => ({
    row: (error.row ?? 0) + 1,
    column: 'CSV',
    message: error.message,
  }));
  const [headers = [], ...records] = result.data;
  const normalizedHeaders = headers.map((header) => header.trim().toLowerCase());
  for (const column of columns) {
    const matches = normalizedHeaders.filter((header) => header === column.toLowerCase());
    if (matches.length > 1) {
      errors.push({ row: 1, column, message: 'This column appears more than once in the header.' });
    }
  }

  if (records.length === 0) {
    errors.push({ row: 1, column: 'CSV', message: 'Add at least one data row below the header.' });
  }

  const rows = records.map((record, index) => {
    const row: CsvRow<K> = {};
    for (const column of columns) {
      const position = normalizedHeaders.indexOf(column.toLowerCase());
      if (position !== -1) row[column] = record[position] ?? '';
    }
    if (record.length !== headers.length) {
      errors.push({
        row: index + 2,
        column: 'CSV',
        message: `Expected ${headers.length} fields but found ${record.length}.`,
      });
    }
    return row;
  });

  return { rows, errors };
}

export function CsvImportDialog<K extends string>({
  title,
  templateFilename,
  description,
  columns,
  validate,
  onClose,
}: CsvImportDialogProps<K>) {
  const [preview, setPreview] = useState<CsvPreview<K> | null>(null);
  const activeRequest = useRef<AbortController | null>(null);
  const inputId = useId();

  useEffect(() => () => activeRequest.current?.abort(), []);

  async function previewFile(file: File) {
    activeRequest.current?.abort();
    const controller = new AbortController();
    activeRequest.current = controller;
    const initial: CsvPreview<K> = { fileName: file.name, rows: [], errors: [], phase: 'loading' };
    setPreview(initial);
    let local = initial;

    try {
      if (!file.name.toLowerCase().endsWith('.csv')) {
        throw new Error('Choose a .csv file.');
      }

      const source = await file.text();
      if (controller.signal.aborted) return;
      const parsed = parseCsv(source, columns);
      local = { ...initial, ...parsed };
      setPreview(local);
      if (parsed.rows.length === 0) {
        setPreview({ ...local, phase: 'complete' });
        return;
      }

      const result = await validate(parsed.rows, controller.signal);
      if (controller.signal.aborted) return;
      setPreview({ ...local, phase: 'complete', errors: [...local.errors, ...result.errors] });
    } catch (error: unknown) {
      if (controller.signal.aborted) return;
      setPreview({
        ...local,
        phase: 'failed',
        message: error instanceof Error ? error.message : 'Unable to validate this file.',
      });
    }
  }

  const errorsByRow = new Map<number, number>();
  for (const { row } of preview?.errors ?? []) {
    errorsByRow.set(row, (errorsByRow.get(row) ?? 0) + 1);
  }

  return (
    <Modal
      isOpen
      onClose={onClose}
      title={title}
      description={description}
      size="lg"
      footer={(
        <>
          <button type="button" onClick={onClose} className={BUTTON_CLASS}>Cancel</button>
          <button type="button" disabled className={`${BUTTON_CLASS} cursor-not-allowed opacity-50`}>
            Import
          </button>
        </>
      )}
    >
      <div className="space-y-4">
        <div
          className="space-y-3 rounded-lg border border-dashed border-[var(--border-default)] p-4"
          onDragOver={(event) => event.preventDefault()}
          onDrop={(event) => {
            event.preventDefault();
            const file = event.dataTransfer.files[0];
            if (file) void previewFile(file);
          }}
        >
          <label htmlFor={inputId} className="block text-sm font-medium">
            Drop a CSV file here or browse for a file.
          </label>
          <input
            id={inputId}
            type="file"
            accept=".csv,text/csv"
            className="block w-full text-sm"
            onChange={(event) => {
              const file = event.currentTarget.files?.[0];
              event.currentTarget.value = '';
              if (file) void previewFile(file);
            }}
          />
          <button
            type="button"
            className={BUTTON_CLASS}
            onClick={() => downloadCsv(templateFilename, toCsv<never>([], columns.map((header) => ({
              header,
              value: () => '',
            }))))}
          >
            Download template
          </button>
        </div>

        {preview ? (
          <>
            <div role="status" className="text-sm">
              <p className="break-all font-medium">{preview.fileName}</p>
              {preview.phase === 'loading' ? <p>Checking CSV rows...</p> : null}
              {preview.phase === 'complete' ? (
                <p>
                  {preview.rows.length} rows checked. {preview.errors.length === 0
                    ? 'No errors found.'
                    : `${preview.errors.length} validation issues found.`}
                </p>
              ) : null}
            </div>

            {preview.message ? <p role="alert" className="text-sm text-[var(--status-danger-text)]">{preview.message}</p> : null}

            {preview.rows.length > 0 ? (
              <div className="max-h-64 overflow-auto rounded-lg border border-[var(--border-subtle)]">
                <table className="w-full text-left text-sm">
                  <caption className="sr-only">CSV preview</caption>
                  <thead className="bg-[var(--bg-subtle)]">
                    <tr>
                      <th scope="col" className="p-2">Row</th>
                      {columns.map((column) => <th key={column} scope="col" className="p-2">{column}</th>)}
                      <th scope="col" className="p-2">Issues</th>
                    </tr>
                  </thead>
                  <tbody>
                    {preview.rows.map((row, index) => (
                      <tr key={index + 2} className="border-t border-[var(--border-subtle)]">
                        <th scope="row" className="p-2">{index + 2}</th>
                        {columns.map((column) => <td key={column} className="p-2">{row[column]}</td>)}
                        <td className="p-2">{errorsByRow.get(index + 2) ?? (preview.phase === 'complete' ? 0 : '-')}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            ) : null}

            {preview.errors.length > 0 ? (
              <section className="space-y-2">
                <h3 className="text-sm font-semibold">Validation errors</h3>
                <ul className="max-h-48 list-disc space-y-1 overflow-auto pl-5 text-sm text-[var(--status-danger-text)]">
                  {[...preview.errors]
                    .sort((first, second) => first.row - second.row)
                    .map(({ row, column, message }, index) => (
                      <li key={`${row}-${column}-${index}`}>Row {row}, {column}. {message}</li>
                    ))}
                </ul>
              </section>
            ) : null}
          </>
        ) : null}
      </div>
    </Modal>
  );
}
