import { useCallback, useEffect, useState } from "react";

import { api } from "./api";
import { onLogLine } from "./live";

export const areas = ["server", "mcwod", "look", "backups", "webhooks"] as const;
export type Area = (typeof areas)[number];
export const areaNames: Record<Area, string> = { server: "Server", mcwod: "McWOD", look: "Look", backups: "Backups", webhooks: "Webhooks" };

// one saved change from GET /api/settings-history, old/new missing = secret or not there
export interface SettingChange {
  time: string;
  area: Area;
  // saved for this world, "*" = all worlds; missing = whole server or only one world
  world?: string;
  id: string;
  label: string;
  old?: string;
  new?: string;
  source: "cli" | "web";
  secret: boolean;
  revertable: boolean;
}

// a save leaves one of these in the log (config reload, wrapper change): read the list again
const SAVE_EVENTS = new Set(["setting_changed", "change_done"]);

export const valueText = (v: string | undefined) => (v === undefined ? "none" : v === "true" ? "on" : v === "false" ? "off" : v === "" ? "(empty)" : v);

// why Revert is off for this entry, null = it can be put back
export function revertLock(c: SettingChange): string | null {
  if (c.revertable) return null;
  if (c.secret) return "Secrets are not kept, set it again on its page";
  if (c.area === "webhooks") return "Change webhooks on the Webhooks page";
  return "Was not set before";
}

// the history, newest first; loads again when the log shows a save from anywhere
export function useSettingsHistory() {
  const [list, setList] = useState<SettingChange[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const load = useCallback(
    () =>
      api.get<SettingChange[]>("/settings-history").then(
        (l) => {
          setList(l);
          setError(null);
        },
        (e: unknown) => setError(e instanceof Error ? e.message : String(e)),
      ),
    [],
  );
  useEffect(() => {
    void load();
    return onLogLine((l) => {
      if (SAVE_EVENTS.has(l.event)) void load();
    });
  }, [load]);
  return { list, error, load };
}
