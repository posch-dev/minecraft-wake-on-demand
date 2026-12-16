import { useEffect, useRef } from "react";

import { useDashboard } from "@/lib/live";
import type { Status } from "@/lib/dashboard";
import { useLoaded, type WorldsView } from "@/lib/worlds";

// reloads when the server changes state or a change ends; returns the key of that status
export function useReloadOnStatus(worlds: { reload: () => void }, onChange?: (status: Status | undefined) => void) {
  const status = useDashboard().view?.status;
  const key = status ? [status.state, status.busy, status.change_at].join("|") : "";
  const last = useRef(key);
  useEffect(() => {
    const first = last.current === "";
    if (key === last.current) return;
    last.current = key;
    // the first frame only says what the page just read
    if (first) return;
    worlds.reload();
    onChange?.(status);
  }, [key, status, worlds, onChange]);
  return key;
}

export function useWorldsOfMine(id: string) {
  const worlds = useLoaded<WorldsView>("/worlds");
  const key = useReloadOnStatus(worlds);
  return { worlds, key, mine: worlds.data?.worlds.find((w) => w.name === id) };
}
