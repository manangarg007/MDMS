const POLL_INTERVAL_MS = 30_000;

export function startPolling(
  load: (signal: AbortSignal, background: boolean) => Promise<void>,
): () => void {
  const controller = new AbortController();
  let timer: number | undefined;

  async function poll(background: boolean) {
    await load(controller.signal, background);
    if (!controller.signal.aborted) {
      timer = window.setTimeout(() => void poll(true), POLL_INTERVAL_MS);
    }
  }

  void poll(false);
  return () => {
    controller.abort();
    window.clearTimeout(timer);
  };
}
