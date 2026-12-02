import axios from 'axios';
import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  deleteMailboxMessage,
  getMailboxMessages,
  markMailAsRead,
} from '../../../services/mailService';
import {
  EmptyState,
  PageHeader,
  StatusBadge,
  useToast,
} from '../../../shared/components';
import { Spinner } from '../../../shared/components/loading';
import type { MailMessage } from '../../../shared/types';

function formatTimestamp(isoString: string): string {
  const parsed = new Date(isoString);
  if (Number.isNaN(parsed.getTime())) return isoString;
  return parsed.toLocaleString('en-IN', {
    dateStyle: 'medium',
    timeStyle: 'short',
  });
}

export default function DevMailboxPage() {
  const { showToast } = useToast();
  const [messages, setMessages] = useState<MailMessage[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadCount, setReloadCount] = useState(0);

  const handleRefresh = useCallback(() => {
    setReloadCount((current) => current + 1);
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    let cancelled = false;

    async function loadMails() {
      setLoading(true);
      setError(null);

      try {
        const data = await getMailboxMessages(controller.signal);
        if (!cancelled) {
          setMessages(data);
        }
      } catch (err: unknown) {
        if (cancelled || axios.isCancel(err) || controller.signal.aborted) {
          return;
        }
        setError(
          err instanceof Error
            ? err.message
            : 'Unable to load /dev/mailbox messages.',
        );
      } finally {
        if (!cancelled) {
          setLoading(false);
        }
      }
    }

    void loadMails();

    return () => {
      cancelled = true;
      controller.abort();
    };
  }, [reloadCount]);

  async function handleMarkRead(mailId: string) {
    try {
      const updated = await markMailAsRead(mailId);
      setMessages((current) =>
        current.map((item) => (item.id === mailId ? updated : item)),
      );
    } catch (err: unknown) {
      showToast({
        type: 'error',
        message: err instanceof Error ? err.message : 'Failed to mark email as read.',
      });
    }
  }

  async function handleDelete(mailId: string) {
    try {
      await deleteMailboxMessage(mailId);
      setMessages((current) => current.filter((item) => item.id !== mailId));
      showToast({ type: 'success', message: 'Removed email from dev mailbox.' });
    } catch (err: unknown) {
      showToast({
        type: 'error',
        message: err instanceof Error ? err.message : 'Failed to delete email.',
      });
    }
  }

  return (
    <main className="mx-auto max-w-4xl space-y-6 px-4 py-8 sm:px-6">
      <PageHeader
        title="Dev Mailbox"
        subtitle="Local email preview inbox backed by db.json /mails for credentials and password-reset testing."
        metadataBadge={<StatusBadge status="info" label={`${messages.length} messages`} />}
        actions={
          <>
            <button
              type="button"
              onClick={handleRefresh}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3.5 py-2 text-sm font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)]"
            >
              Refresh
            </button>
            <Link
              to="/login"
              className="rounded-lg bg-[var(--accent)] px-3.5 py-2 text-sm font-semibold text-white hover:bg-[var(--accent-hover)]"
            >
              Back to Login
            </Link>
          </>
        }
      />

      {loading ? (
        <div className="flex items-center justify-center py-12">
          <Spinner size="lg" />
        </div>
      ) : error ? (
        <EmptyState
          title="Could not load mailbox"
          description={error}
          action={{ label: 'Retry', onClick: handleRefresh }}
        />
      ) : messages.length === 0 ? (
        <EmptyState
          title="Mailbox is empty"
          description="Trigger a Forgot Password request or create a Zone Admin / Customer to preview outgoing emails here."
        />
      ) : (
        <ul className="space-y-4">
          {messages.map((mail) => (
            <li
              key={mail.id}
              className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]"
            >
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div className="space-y-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <StatusBadge
                      status={mail.type === 'password-reset' ? 'warning' : 'info'}
                      label={mail.type === 'password-reset' ? 'Password Reset' : 'Credentials'}
                      size="sm"
                    />
                    {!mail.read ? (
                      <StatusBadge status="active" label="Unread" size="sm" />
                    ) : null}
                    <span className="font-mono text-xs text-[var(--text-muted)]">
                      {mail.id}
                    </span>
                  </div>
                  <h2 className="text-base font-semibold text-[var(--text-primary)]">
                    {mail.subject}
                  </h2>
                  <p className="text-xs text-[var(--text-secondary)]">
                    From <span className="font-medium">{mail.from}</span> → To{' '}
                    <span className="font-medium">{mail.to}</span> ·{' '}
                    {formatTimestamp(mail.createdAt)}
                  </p>
                </div>

                <div className="flex shrink-0 items-center gap-2">
                  {!mail.read ? (
                    <button
                      type="button"
                      onClick={() => void handleMarkRead(mail.id)}
                      className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-2.5 py-1 text-xs font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)]"
                    >
                      Mark Read
                    </button>
                  ) : null}
                  <button
                    type="button"
                    onClick={() => void handleDelete(mail.id)}
                    className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-2.5 py-1 text-xs font-medium text-[var(--status-danger-text)] hover:bg-[var(--bg-subtle)]"
                  >
                    Delete
                  </button>
                </div>
              </div>

              <pre className="mt-4 whitespace-pre-wrap rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] p-4 font-sans text-sm leading-relaxed text-[var(--text-primary)]">
                {mail.body}
              </pre>

              {mail.resetUrl ? (
                <div className="mt-3 flex flex-wrap items-center justify-between gap-2">
                  <Link
                    to={mail.resetUrl}
                    className="inline-flex items-center rounded-lg bg-[var(--accent)] px-3.5 py-2 text-xs font-semibold text-white hover:bg-[var(--accent-hover)]"
                  >
                    Open Reset Link
                  </Link>
                  <span className="font-mono text-xs text-[var(--text-muted)]">
                    {mail.resetUrl}
                  </span>
                </div>
              ) : null}
            </li>
          ))}
        </ul>
      )}
    </main>
  );
}
