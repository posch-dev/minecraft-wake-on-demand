import { describe, expect, it } from "vitest";

import { crossesMidnight, DAYS, formatWindow, parseWindow, overlaps, pieces, takenPieces, timeOf } from "./timeWindow";

describe("time window", () => {
  it.each(["23:00-07:00", "mon,fri 23:00-07:00", "sat 18:00-23:30"])("keeps %s as it is", (text) => {
    expect(formatWindow(parseWindow(text)!)).toBe(text);
  });

  it("reads no days as every day and empty as no window", () => {
    expect(parseWindow("08:00-09:00")?.days).toEqual(DAYS);
    expect(parseWindow("")).toBeNull();
  });

  it("sorts the days from Monday", () => {
    expect(formatWindow({ days: ["fri", "mon"], from: "08:00", to: "09:00" })).toBe("mon,fri 08:00-09:00");
  });

  it("sees overlaps over midnight and per day", () => {
    const w = (text: string) => parseWindow(text)!;
    expect(overlaps(w("18:00-19:00"), w("17:00-20:00"))).toBe(true);
    expect(overlaps(w("18:00-19:00"), w("19:00-07:00"))).toBe(false);
    expect(overlaps(w("fri 23:00-02:00"), w("sat 01:00-03:00"))).toBe(true);
    expect(overlaps(w("fri 23:00-02:00"), w("sun 01:00-03:00"))).toBe(false);
  });

  it("shows only what the other window covers on the day", () => {
    const w = (text: string) => parseWindow(text)!;
    expect(takenPieces(w("19:00-07:00"), w("18:00-19:00"))).toEqual([{ left: 75, width: (60 / 1440) * 100 }]);
    expect(takenPieces(w("17:00-20:00"), w("18:00-19:00"))).toEqual([{ left: 75, width: (60 / 1440) * 100 }]);
    expect(takenPieces(w("mon 08:00-09:00"), w("fri 23:00-02:00"))).toEqual([]);
    expect(takenPieces(w("sat 08:00-09:00"), w("fri 23:00-02:00"))).toEqual([{ left: 0, width: (120 / 1440) * 100 }]);
  });

  it("fills two pieces over midnight, one up to midnight", () => {
    expect(pieces("18:00", "06:00")).toEqual([{ left: 0, width: 25 }, { left: 75, width: 25 }]);
    expect(pieces("18:00", "00:00")).toEqual([{ left: 75, width: 25 }]);
    expect(crossesMidnight("18:00", "06:00")).toBe(true);
    expect(crossesMidnight("18:00", "00:00")).toBe(false);
  });

  it("runs on over midnight", () => {
    expect([timeOf(-15), timeOf(1440), timeOf(75)]).toEqual(["23:45", "00:00", "01:15"]);
  });
});
