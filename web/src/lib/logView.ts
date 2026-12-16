import { hashParams } from "./fieldFocus";
import { logFilters, logLevels, logSources, type LogLevel, type LogLine } from "./log";

// time presets, last = an own from/to
export const logRanges = ["any", "1h", "24h", "7d", "custom"] as const;
type LogRange = (typeof logRanges)[number];

const HOUR_MS = 3_600_000;
const presetMs: Record<string, number> = { "1h": HOUR_MS, "24h": 24 * HOUR_MS, "7d": 168 * HOUR_MS };

// what the log page shows; `from` and `to` are datetime-local texts and count only with range custom
export interface LogView {
  filter: string;
  level: LogLevel;
  source: string;
  search: string;
  range: LogRange;
  from: string;
  to: string;
}

export const defaultView: LogView = { filter: "all", level: "info", source: "all", search: "", range: "any", from: "", to: "" };

const pick = <T extends string>(value: string | null, allowed: readonly T[], fallback: T): T => (allowed.includes(value as T) ? (value as T) : fallback);

// the view from a location hash like #/log?level=warning&q=gronkh; unknown values fall back to the default
export function readView(hash: string): LogView {
  const p = hashParams(hash);
  return {
    filter: pick(p.get("filter"), logFilters, defaultView.filter),
    level: pick(p.get("level"), logLevels, defaultView.level),
    source: pick(p.get("source"), logSources, defaultView.source),
    search: p.get("q") ?? "",
    range: pick(p.get("range"), logRanges, defaultView.range),
    from: p.get("from") ?? "",
    to: p.get("to") ?? "",
  };
}

// the hash for a view, only what differs from the default, so the plain page keeps its short link
export function viewHash(v: LogView): string {
  const p = new URLSearchParams();
  if (v.filter !== defaultView.filter) p.set("filter", v.filter);
  if (v.level !== defaultView.level) p.set("level", v.level);
  if (v.source !== defaultView.source) p.set("source", v.source);
  if (v.search) p.set("q", v.search);
  if (v.range !== defaultView.range) p.set("range", v.range);
  if (v.range === "custom" && v.from) p.set("from", v.from);
  if (v.range === "custom" && v.to) p.set("to", v.to);
  const q = p.toString();
  return "#/log" + (q ? "?" + q : "");
}

// the time limits in ms, null = open
function bounds(v: LogView, now: number): { from: number | null; to: number | null } {
  if (v.range === "custom") {
    const at = (s: string) => (s && !Number.isNaN(Date.parse(s)) ? Date.parse(s) : null);
    return { from: at(v.from), to: at(v.to) };
  }
  return { from: v.range === "any" ? null : now - presetMs[v.range], to: null };
}

// the row passes level, kind, source, time range and the search (text or player, no case)
export function logMatches(l: LogLine, v: LogView, now: number): boolean {
  const { from, to } = bounds(v, now);
  const at = Date.parse(l.time);
  const q = v.search.trim().toLowerCase();
  return (
    logLevels.indexOf(l.level) >= logLevels.indexOf(v.level) &&
    (v.filter === "all" || l.group === v.filter) &&
    (v.source === "all" || l.source === v.source) &&
    (from === null || at >= from) &&
    (to === null || at <= to) &&
    (!q || l.text.toLowerCase().includes(q) || !!l.player?.toLowerCase().includes(q))
  );
}

// the query the export takes, the same limits the page applies; times as ISO so the server reads them the same
export function viewQuery(v: LogView, now: number): string {
  const { from, to } = bounds(v, now);
  const p = new URLSearchParams({ filter: v.filter, level: v.level, source: v.source, search: v.search.trim().toLowerCase() });
  if (from !== null) p.set("from", new Date(from).toISOString());
  if (to !== null) p.set("to", new Date(to).toISOString());
  return p.toString();
}

// splits text at the hits of a search, no case; hit pieces are the ones to mark
export function splitHits(text: string, search: string): { text: string; hit: boolean }[] {
  const q = search.trim().toLowerCase();
  if (!q) return [{ text, hit: false }];
  const low = text.toLowerCase();
  const out: { text: string; hit: boolean }[] = [];
  let at = 0;
  for (let i = low.indexOf(q); i >= 0; i = low.indexOf(q, at)) {
    if (i > at) out.push({ text: text.slice(at, i), hit: false });
    out.push({ text: text.slice(i, i + q.length), hit: true });
    at = i + q.length;
  }
  if (at < text.length) out.push({ text: text.slice(at), hit: false });
  return out;
}
