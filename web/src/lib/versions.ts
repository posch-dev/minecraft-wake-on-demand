import { useEffect, useState } from "react";

import type { Setting } from "@/data/gameSettings";
import { api } from "./api";

// the Minecraft versions of a server type; null = not loaded (or no list), then the version is typed
export function useVersions(type: string | undefined) {
  const [loaded, setLoaded] = useState<{ type: string; list: string[] | null } | null>(null);
  useEffect(() => {
    if (!type) return;
    let stale = false;
    api.get<string[]>("/server/versions?type=" + encodeURIComponent(type)).then(
      (list) => !stale && setLoaded({ type, list }),
      () => !stale && setLoaded({ type, list: null }),
    );
    return () => {
      stale = true;
    };
  }, [type]);
  return loaded && loaded.type === type ? loaded.list : null;
}

// the version setting with the list of its type; the values in `keep` stay in it even when the server does not list them
export function withVersions(s: Setting, versions: string[] | null, keep: (string | undefined)[]): Setting {
  if (s.id !== "version") return s;
  if (!versions) return { ...s, kind: "text" };
  const extra = [...new Set(keep)].filter((v): v is string => !!v && !versions.includes(v));
  return { ...s, choices: [...extra, ...versions].map((v) => ({ value: v, label: v })) };
}
