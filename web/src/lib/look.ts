import { useEffect, useState } from "react";

import { api } from "./api";
import type { Staged } from "./settingsForm";

export interface MotdRun {
  text: string;
  color: string;
  format: string;
}

export interface LookPreview {
  base: "custom" | "default" | "world" | "none" | "broken";
  version: string;
  asleep: MotdRun[][];
  waking: MotdRun[][];
  online: MotdRun[][];
  own_asleep: boolean;
  own_waking: boolean;
}

export type LookState = "asleep" | "waking" | "online";

export const lookStates: LookState[] = ["online", "waking", "asleep"];

const PREVIEW_DELAY_MS = 200;

// the icon with the badge of the edits, drawn by the server; the version busts the cache after an upload
export function iconUrl(state: LookState, values: Record<string, string>, version: string, world?: string, source?: string) {
  // an empty badge-dot would read as off, a missing one keeps the saved value
  const q = new URLSearchParams({ v: version });
  for (const id of ["badge", "badge-dot", "badge-corner"]) if (values[id] !== undefined) q.set(id, values[id]);
  if (world) q.set("world", world);
  if (source) q.set("icon-source", source);
  return `/api/look/icon/${state}?${q}`;
}

// asks the server what the edits look like, debounced; refresh() asks again (after an upload)
export function useLookPreview(values: Record<string, string>, always = false, world?: string) {
  const [preview, setPreview] = useState<LookPreview | null>(null);
  const [tick, setTick] = useState(0);
  const ready = always || Object.keys(values).length > 0;

  useEffect(() => {
    if (!ready) return;
    let stale = false;
    const id = setTimeout(() => api.post<LookPreview>("/look/preview", { values, world }).then((p) => !stale && setPreview(p), () => {}), PREVIEW_DELAY_MS);
    return () => {
      stale = true;
      clearTimeout(id);
    };
  }, [values, ready, tick, world]);

  return { preview, refresh: () => setTick((t) => t + 1) };
}

// a picked or removed image per state, kept until Save; a blob is a picture, null = back to the default
export type StagedIcons = Partial<Record<LookState, { blob: Blob; url: string } | null>>;

const iconPath = (state: LookState, remove: boolean, world?: string) => (state === "online" ? "/look/icon" : "/look/icon/" + state) + (remove ? "/remove" : "") + (world ? "?world=" + encodeURIComponent(world) : "");

// the icons of the page as part of its Save: pick / remove only stages, Save sends them, Cancel drops them
export function useStagedIcons(world?: string) {
  const [kept, setKept] = useState<{ world?: string; icons: StagedIcons }>({ world, icons: {} });
  // another world starts empty
  const icons = kept.world === world ? kept.icons : {};

  // a data: URL, because the CSP allows no blob: images
  const put = (state: LookState, blob: Blob | null) => {
    const set = (url: string | null) => setKept((k) => ({ world, icons: { ...(k.world === world ? k.icons : {}), [state]: blob && url ? { blob, url } : null } }));
    if (!blob) return set(null);
    const reader = new FileReader();
    reader.onload = () => set(String(reader.result));
    reader.readAsDataURL(blob);
  };
  const drop = () => setKept({ world, icons: {} });
  const staged: Staged = {
    labels: lookStates.filter((s) => s in icons).map((s) => `Icon ${s}: ${icons[s] ? "new picture" : "back to the default"}`),
    commit: async () => {
      for (const s of lookStates.filter((x) => x in icons)) {
        const path = iconPath(s, !icons[s], world);
        try {
          await (icons[s] ? api.upload(path, icons[s].blob) : api.post(path));
        } catch (e) {
          return e instanceof Error && e.message ? e.message : "Could not save the icon.";
        }
      }
      drop();
      return null;
    },
    drop,
  };
  return { icons, put, staged };
}
