import { useEffect, useRef, useSyncExternalStore } from "react";

import { loadAuth } from "./auth";
import type { RestoreDone } from "./backups";
import type { Dashboard } from "./dashboard";
import type { LogLine } from "./log";

interface Snap {
  view: Dashboard | null;
  live: boolean;
}

let snap: Snap = { view: null, live: false };
const subs = new Set<() => void>();
// events beside the dashboard frame, by SSE name
const named: Record<string, Set<(data: never) => void>> = { log_line: new Set(), restore_done: new Set(), world_items: new Set() };
let source: EventSource | null = null;
let users = 0;
let retry: ReturnType<typeof setTimeout> | undefined;

function set(next: Partial<Snap>) {
  snap = { ...snap, ...next };
  subs.forEach((f) => f());
}

function connect() {
  source?.close();
  const es = (source = new EventSource("/api/events"));
  es.onopen = () => {
    set({ live: true });
    // maybe a restarted McWOD: without login its CSRF token is a new one
    void loadAuth().catch(() => {});
  };
  es.addEventListener("dashboard", (e) => set({ view: JSON.parse((e as MessageEvent<string>).data) as Dashboard, live: true }));
  for (const [name, subs] of Object.entries(named)) es.addEventListener(name, (e) => subs.forEach((f) => f(JSON.parse((e as MessageEvent<string>).data) as never)));
  es.onerror = () => {
    set({ live: false });
    // a 401 or a stopped server ends the stream for good (no browser retry): check the login, then try again
    if (es.readyState === EventSource.CLOSED) {
      retry = setTimeout(() => void loadAuth().catch(() => {}).then(() => users > 0 && source === es && connect()), 3000);
    }
  };
}

function on<T>(name: string, f: (data: T) => void) {
  named[name].add(f);
  return () => void named[name].delete(f);
}

// rows of the McWOD log as they happen; the stream itself comes from useDashboard
export const onLogLine = (f: (l: LogLine) => void) => on("log_line", f);

export const onRestoreDone = (f: (d: RestoreDone) => void) => on("restore_done", f);

export const onWorldItems = (f: () => void) => on("world_items", f);

// why actions are off while the stream is down, undefined when live or never connected yet
export const offlineReason = (s: Snap) => (s.view && !s.live ? "McWOD is not reachable, reconnecting..." : undefined);

// one shared stream while any page uses it; the browser reconnects by itself, the server sends a fresh frame first
export function useDashboard(): Snap {
  useEffect(() => {
    if (users++ === 0) connect();
    return () => {
      if (--users > 0) return;
      source?.close();
      source = null;
      clearTimeout(retry);
      set({ view: null, live: false });
    };
  }, []);
  return useSyncExternalStore(
    (f) => (subs.add(f), () => subs.delete(f)),
    () => snap,
  );
}

// calls f when the server state or busy flag of the dashboard changes (not on the first frame)
export function useOnServerChange(view: Dashboard | null, f: () => void) {
  const key = view ? `${view.status?.state}|${view.status?.busy}` : null;
  const last = useRef(key);
  const latest = useRef(f);
  useEffect(() => {
    latest.current = f;
  });
  useEffect(() => {
    if (key === last.current) return;
    last.current = key;
    latest.current();
  }, [key]);
}
