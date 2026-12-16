import { useEffect, useState } from "react";

import { api } from "./api";
import { onLogLine, useDashboard } from "./live";

export const logLevels = ["debug", "info", "warning", "error"] as const;
export type LogLevel = (typeof logLevels)[number];

export interface LogLine {
  time: string;
  event: string;
  player?: string;
  text: string;
  group: "wake" | "state" | "player" | "deny";
  symbol: string;
  level: LogLevel;
  source: LogSource;
}

// who asked: cli (control socket), web, auto (proxy, schedule, timers); "all" first
export const logSources = ["all", "cli", "web", "auto"] as const;
type LogSource = Exclude<(typeof logSources)[number], "all">;

export const logFilters = ["all", "wake", "state", "player", "deny"] as const;

const MAX = 5000;
const key = (l: LogLine) => `${l.time}|${l.event}|${l.player}|${l.text}`;

// history, then live rows; subscribes before the fetch and drops what history already holds
export function useLog(): { lines: LogLine[] | null; live: boolean } {
  const { live } = useDashboard();
  const [lines, setLines] = useState<LogLine[] | null>(null);
  useEffect(() => {
    if (!live) return;
    const early: LogLine[] = [];
    let loaded = false;
    let dead = false;
    const off = onLogLine((l) => (loaded ? setLines((p) => [...(p ?? []), l].slice(-MAX)) : early.push(l)));
    api
      .get<LogLine[]>("/log")
      .then((history) => {
        if (dead) return;
        const seen = new Set(history.map(key));
        loaded = true;
        setLines([...history, ...early.filter((l) => !seen.has(key(l)))]);
      })
      .catch(() => {});
    return () => {
      dead = true;
      off();
    };
  }, [live]);
  return { lines, live };
}
