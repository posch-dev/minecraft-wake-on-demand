import { describe, expect, it } from "vitest";

import { heatPercent, span } from "./trend";

describe("span", () => {
  it("places a stretch on the axis", () => expect(span(25, 75, 0, 100)).toEqual({ left: 25, width: 50 }));
  it("clips to the axis", () => expect(span(-50, 20, 0, 100)).toEqual({ left: 0, width: 20 }));
  it("keeps a short stretch visible", () => expect(span(10, 10, 0, 1000).width).toBeGreaterThan(0));
});

describe("heatPercent", () => {
  it("is 0 for an empty cell", () => expect(heatPercent(0, 50)).toBe(0));
  it("shows a quiet cell", () => expect(heatPercent(1, 1000)).toBeGreaterThanOrEqual(15));
  it("tops out at 100", () => expect(heatPercent(50, 50)).toBe(100));
});
