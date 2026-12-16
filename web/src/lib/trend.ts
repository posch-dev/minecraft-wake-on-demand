import { useEffect, useState } from "react";

import { api } from "./api";
import { useDashboard } from "./live";

export type Range = "day" | "week" | "month";

export const ranges: { id: Range; label: string }[] = [
  { id: "day", label: "24 hours" },
  { id: "week", label: "7 days" },
  { id: "month", label: "30 days" },
];

interface PlayerTrend {
  name: string;
  seconds: number;
  sessions: number;
}

export interface Trend {
  range: Range;
  from: string;
  bucket_seconds: number;
  online_buckets: number[];
  wake_buckets: number[];
  online_seconds: number;
  wakes: number;
  saved_seconds: number;
  saved_kwh?: number;
  players: PlayerTrend[];
  sessions: { name: string; start: string; end?: string }[];
  // play seconds per weekday x hour, Monday first, index = weekday * 24 + hour
  heat: number[];
}

const WEEKDAYS = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];
export const weekday = (i: number) => WEEKDAYS[i];

// where a stretch sits on the time axis, in percent; at least a sliver wide so short sessions stay visible
export function span(start: number, end: number, from: number, to: number) {
  const a = Math.min(Math.max(start, from), to);
  const b = Math.min(Math.max(end, from), to);
  return { left: ((a - from) / (to - from)) * 100, width: Math.max(((b - a) / (to - from)) * 100, 0.6) };
}

// share of the busiest cell, 0 for an empty one, else 15..100 so a quiet hour still shows
export const heatPercent = (value: number, max: number) => (value <= 0 || max <= 0 ? 0 : Math.round(15 + (value / max) * 85));

export const rangeEnd = (t: Trend) => new Date(t.from).getTime() + t.online_buckets.length * t.bucket_seconds * 1000;

// numbers for one range; read again when the server state or who is on changes
export function useTrend(range: Range) {
  const { view } = useDashboard();
  const [trend, setTrend] = useState<Trend | null>(null);
  const [error, setError] = useState<string | null>(null);
  const key = view ? (view.status?.state ?? "") + "|" + view.players.map((p) => p.name).join(",") : "";
  useEffect(() => {
    let live = true;
    api.get<{ ok: boolean; error?: string; trend?: Trend }>("/trend/" + range).then(
      (r) => live && (r.trend ? (setTrend(r.trend), setError(null)) : setError(r.error ?? "failed")),
      (e: unknown) => live && setError(e instanceof Error ? e.message : String(e)),
    );
    return () => {
      live = false;
    };
  }, [range, key]);
  // keeps the last numbers while the next range loads, so nothing jumps
  return { trend, error, loading: trend?.range !== range };
}
