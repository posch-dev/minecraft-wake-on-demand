import { useCallback, useEffect, useRef, useState } from "react";

const MAX = 2000;
const FLUSH_MS = 50;

// server console tail while active (the first 200 lines come at once, so lines are batched); pushed lines are the typed commands and their answers
export function useConsole(active: boolean) {
  const [lines, setLines] = useState<string[]>([]);
  const [ended, setEnded] = useState(false);
  const [run, setRun] = useState(0);
  const pending = useRef({ lines: [] as string[], fresh: false });
  const timer = useRef<ReturnType<typeof setTimeout>>(undefined);

  const push = useCallback((...add: string[]) => {
    pending.current.lines.push(...add);
    timer.current ??= setTimeout(() => {
      timer.current = undefined;
      const { lines: batch, fresh } = pending.current;
      pending.current = { lines: [], fresh: false };
      setLines((p) => [...(fresh ? [] : p), ...batch].slice(-MAX));
    }, FLUSH_MS);
  }, []);

  useEffect(() => {
    if (!active) return;
    pending.current.fresh = true;
    const es = new EventSource("/api/console");
    const stop = (why: string) => {
      es.close();
      setEnded(true);
      push(`-- ${why} --`);
    };
    const line = (e: Event) => (JSON.parse((e as MessageEvent<string>).data) as { line?: string }).line ?? "";
    es.onopen = () => setEnded(false);
    es.addEventListener("console", (e) => push(line(e)));
    es.addEventListener("console_end", (e) => stop(`console ended: ${line(e)}`));
    es.onerror = () => stop("console disconnected");
    return () => es.close();
  }, [active, run, push]);

  return { lines, ended, push, reconnect: () => setRun((r) => r + 1) };
}
