import { useSyncExternalStore } from "react";

import { api, ApiError } from "./api";

export interface Uninstall {
  ok: boolean;
  error?: string;
  phase: string;
  server_done: boolean;
  steps: string[];
  // world to the backup that stays on the server PC
  backups: Record<string, string>;
  reason?: string;
  // what the user does by hand at the end, missing = nothing
  manual?: string;
  word?: string;
  server_plan?: string[];
  device_plan?: string[];
}

export const uninstallPlan = () => api.get<Uninstall>("/uninstall");
export const uninstallStatus = () => api.get<Uninstall>("/uninstall/status");
export const uninstallStart = (word: string, password: string) => api.post<Uninstall>("/uninstall", { word, password });

export const running = (u: Uninstall) => u.phase === "server" || u.phase === "device";

// plan lines: "delete ..." goes, everything else (keep backup, stay folder) stays
export const splitPlan = (lines: string[] = []) => ({ goes: lines.filter((l) => l.startsWith("delete")), stays: lines.filter((l) => !l.startsWith("delete")) });

// what is gone and what is not after a stop
export const goneText = (u: Uninstall) => (u.server_done ? "The server PC is clean. This device is not." : "This device is not touched yet.");

// a plan line without its verb, the heading above it says it already
export const lineText = (l: string) => l.replace(/^(delete|keep|stay) /, "");

// McWOD is not answering: network error or a proxy in front of it saying so, not a 401 or 403
export const unreachable = (e: unknown) => !(e instanceof ApiError) || [502, 503, 504].includes(e.status);

// the end page replaces the whole app: McWOD is gone or locked, nothing may reload or reconnect
let ended: Uninstall | null = null;
const subs = new Set<() => void>();

export function endUninstall(u: Uninstall) {
  ended = u;
  subs.forEach((f) => f());
}

// the reply the end page shows, null while the app runs on
export const useUninstallEnd = () =>
  useSyncExternalStore(
    (f) => (subs.add(f), () => subs.delete(f)),
    () => ended,
  );
