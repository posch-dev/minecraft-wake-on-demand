import { useCallback, useRef } from "react";

import { api } from "./api";

const STALE_MS = 30_000;

// command and player names for Tab, asked from the server when you focus the field and the last answer is older than half a minute
export function useCompletionLists() {
  const lists = useRef({ commands: [] as string[], players: [] as string[], at: 0 });
  const refresh = useCallback(() => {
    if (Date.now() - lists.current.at < STALE_MS) return;
    lists.current.at = Date.now();
    api.get<{ commands: string[]; players: string[] }>("/console/complete").then(
      (r) => (lists.current = { ...r, at: Date.now() }),
      () => (lists.current.at = 0),
    );
  }, []);
  return { lists, refresh };
}
