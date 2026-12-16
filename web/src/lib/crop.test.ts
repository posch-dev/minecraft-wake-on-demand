import { describe, expect, it } from "vitest";

import { clampCrop, drag, maxSide, minSide, startCrop, withZoom, zoomAt, zoomBy } from "./crop";

describe("crop", () => {
  it("starts with the shorter edge filling the square, centred", () => {
    expect(startCrop(400, 200)).toEqual({ side: 200, cx: 200, cy: 100 });
  });

  it("keeps the square inside the picture while zoomed in", () => {
    const c = clampCrop({ side: 100, cx: -50, cy: 999 }, 400, 200);
    expect(c).toEqual({ side: 100, cx: 50, cy: 150 });
  });

  it("centres a picture that is smaller than the square on that axis", () => {
    const c = clampCrop({ side: 400, cx: 10, cy: 10 }, 400, 200);
    expect(c).toEqual({ side: 400, cx: 200, cy: 100 });
  });

  it("limits zoom out to the whole picture and zoom in to MAX_ZOOM", () => {
    expect(zoomBy(startCrop(400, 200), 0.1, 400, 200).side).toBe(maxSide(400, 200));
    expect(zoomBy(startCrop(400, 200), 100, 400, 200).side).toBe(minSide(400, 200));
  });

  it("slider position and side go both ways", () => {
    const c = withZoom(startCrop(400, 200), 0.5, 400, 200);
    expect(zoomAt(c.side, 400, 200)).toBeCloseTo(0.5);
    expect(zoomAt(maxSide(400, 200), 400, 200)).toBeCloseTo(0);
    expect(zoomAt(minSide(400, 200), 400, 200)).toBeCloseTo(1);
  });

  it("dragging moves the picture with the finger", () => {
    const c = drag(startCrop(400, 200), 64, 0, 256, 400, 200);
    expect(c.cx).toBe(150);
    expect(c.cy).toBe(100);
  });
});
