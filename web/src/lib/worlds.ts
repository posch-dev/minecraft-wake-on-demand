import { useCallback, useEffect, useState } from "react";

import { api, ApiError } from "./api";

export interface World {
  name: string;
  size_bytes: number;
  modified: string;
  selected: boolean;
  is_new: boolean;
  // symbol, see lib/worldItems; none = all taken
  item?: string;
}

export interface WorldDetail {
  hardcore: boolean;
  own: Record<string, string>;
  packs: { name: string }[];
}

export interface WorldsView {
  worlds: World[];
  busy?: string;
  locks: Record<string, string>;
  details: Record<string, WorldDetail>;
}

export interface Pack {
  name: string;
  size_bytes: number;
  enabled?: boolean;
  builtin: boolean;
  pending: boolean;
  modrinth_slug?: string;
  modrinth_name?: string;
  modrinth_version?: string;
}

export interface PackUpdate {
  name: string;
  slug: string;
  current: string;
  latest: string;
  available: boolean;
}

export interface PacksView {
  packs: Pack[];
  updates: PackUpdate[];
  // pack name to its row text, missing = nothing to say
  notes: Record<string, string>;
}

export interface Hit {
  slug: string;
  name: string;
  downloads: number;
  summary: string;
  author: string;
  icon_url: string;
}

// a result line: ok = green, else red
export interface Say {
  ok: boolean;
  text: string;
}

export const errorText = (e: unknown, fallback = "Failed.") => (e instanceof ApiError && e.message ? e.message : fallback);

// GET a path now and again on reload(); a null path loads nothing
export function useLoaded<T>(path: string | null) {
  const [state, setState] = useState<{ data?: T; error?: string }>({});
  const [tick, setTick] = useState(0);
  useEffect(() => {
    if (!path) return;
    let stale = false;
    api.get<T>(path).then(
      (data) => !stale && setState({ data }),
      (e) => !stale && setState({ error: errorText(e, "Could not load.") }),
    );
    return () => {
      stale = true;
    };
  }, [path, tick]);
  return { ...state, reload: useCallback(() => setTick((t) => t + 1), []) };
}
