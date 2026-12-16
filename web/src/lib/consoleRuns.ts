import { useEffect, useState } from "react";

import { api } from "./api";
import type { MotdRun } from "./look";

const CACHE_MAX = 3000;
const BATCH = 200;
const cache = new Map<string, MotdRun[] | null>();

// lines that may carry colour codes or chat JSON; the rest is plain and never asked
const wantsRuns = (line: string) => /§|^[{["]|\]: ?[{["]/.test(line);

// coloured pieces of the lines the server could read colours from, from the server (one parser for MOTD and console); null = plain
export function useRuns(lines: string[]): (line: string) => MotdRun[] | null {
  const [, bump] = useState(0);
  useEffect(() => {
    const need = [...new Set(lines.filter((l) => wantsRuns(l) && !cache.has(l)))];
    if (need.length === 0) return;
    let stale = false;
    void (async () => {
      for (let i = 0; i < need.length; i += BATCH) {
        const part = need.slice(i, i + BATCH);
        try {
          const runs = await api.post<MotdRun[][]>("/console/format", { lines: part });
          part.forEach((l, k) => cache.set(l, runs[k].length > 1 || runs[k][0]?.color || runs[k][0]?.format ? runs[k] : null));
        } catch {
          part.forEach((l) => cache.set(l, null));
        }
      }
      while (cache.size > CACHE_MAX) cache.delete(cache.keys().next().value!);
      if (!stale) bump((n) => n + 1);
    })();
    return () => {
      stale = true;
    };
  }, [lines]);
  return (line) => cache.get(line) ?? null;
}
