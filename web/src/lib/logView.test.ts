import { describe, expect, it } from "vitest";

import type { LogLine } from "./log";
import { defaultView, logMatches, readView, splitHits, viewHash, viewQuery } from "./logView";

const NOW = Date.parse("2026-12-11T12:00:00Z");
const line = (o: Partial<LogLine> = {}): LogLine => ({ time: "2026-12-11T11:30:00Z", event: "player_join", player: "Notch", text: "Notch joined", group: "player", symbol: "+", level: "info", source: "auto", ...o });

describe("log view in the url", () => {
  it("keeps the plain page short", () => {
    expect(viewHash(defaultView)).toBe("#/log");
  });

  it("round trips every field", () => {
    const v = { filter: "deny", level: "warning" as const, source: "web", search: "Gronkh joined", range: "custom" as const, from: "2026-12-10T08:00", to: "2026-12-11T09:30" };
    expect(readView(viewHash(v))).toEqual(v);
  });

  it("drops unknown values and leaves the times of a preset out", () => {
    expect(readView("#/log?filter=nope&level=loud&source=x&range=year")).toEqual(defaultView);
    expect(viewHash({ ...defaultView, range: "24h", from: "2026-12-10T08:00" })).toBe("#/log?range=24h");
  });
});

describe("log matches", () => {
  it("filters by level, kind and source", () => {
    expect(logMatches(line({ level: "debug" }), defaultView, NOW)).toBe(false);
    expect(logMatches(line(), { ...defaultView, filter: "wake" }, NOW)).toBe(false);
    expect(logMatches(line(), { ...defaultView, source: "web" }, NOW)).toBe(false);
    expect(logMatches(line({ source: "web" }), { ...defaultView, source: "web" }, NOW)).toBe(true);
  });

  it("searches text and player, no case", () => {
    expect(logMatches(line(), { ...defaultView, search: " NOTCH " }, NOW)).toBe(true);
    expect(logMatches(line({ text: "x" }), { ...defaultView, search: "notch" }, NOW)).toBe(true);
    expect(logMatches(line(), { ...defaultView, search: "gronkh" }, NOW)).toBe(false);
  });

  it("limits the time by preset and by custom range", () => {
    expect(logMatches(line(), { ...defaultView, range: "1h" }, NOW)).toBe(true);
    expect(logMatches(line({ time: "2026-12-11T10:30:00Z" }), { ...defaultView, range: "1h" }, NOW)).toBe(false);
    const custom = { ...defaultView, range: "custom" as const, from: "2026-12-11T11:00:00Z", to: "2026-12-11T11:45:00Z" };
    expect(logMatches(line(), custom, NOW)).toBe(true);
    expect(logMatches(line({ time: "2026-12-11T11:50:00Z" }), custom, NOW)).toBe(false);
    expect(logMatches(line(), { ...custom, from: "nonsense", to: "" }, NOW)).toBe(true);
  });

  it("gives the export the same limits as ISO times", () => {
    const q = new URLSearchParams(viewQuery({ ...defaultView, range: "1h", source: "cli", search: " Notch" }, NOW));
    expect(q.get("from")).toBe("2026-12-11T11:00:00.000Z");
    expect(q.get("source")).toBe("cli");
    expect(q.get("search")).toBe("notch");
    expect(q.has("to")).toBe(false);
  });
});

describe("hits", () => {
  it("marks every hit and keeps the original case", () => {
    expect(splitHits("Notch and notch", "NOTCH")).toEqual([
      { text: "Notch", hit: true },
      { text: " and ", hit: false },
      { text: "notch", hit: true },
    ]);
  });

  it("gives the whole text when nothing is searched or found", () => {
    expect(splitHits("abc", " ")).toEqual([{ text: "abc", hit: false }]);
    expect(splitHits("abc", "x")).toEqual([{ text: "abc", hit: false }]);
  });
});
