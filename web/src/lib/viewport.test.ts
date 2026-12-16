import { describe, expect, it } from "vitest";

import { appBox, keyboardState } from "./viewport";

describe("appBox", () => {
  it("follows the visual viewport when the keyboard is open", () => {
    expect(appBox({ height: 410.4, offsetTop: 0.6, scale: 1 })).toEqual({ height: 410, top: 1 });
  });
  it("never goes above the top", () => {
    expect(appBox({ height: 700, offsetTop: -3, scale: 1 })?.top).toBe(0);
  });
  it("leaves a pinch-zoomed page alone", () => {
    expect(appBox({ height: 300, offsetTop: 50, scale: 2 })).toBeNull();
  });
});

describe("keyboardState", () => {
  it("is open only with a focused field and a clearly lower screen", () => {
    expect(keyboardState(740, 440, true).keyboard).toBe(true);
    expect(keyboardState(740, 440, false).keyboard).toBe(false);
    expect(keyboardState(740, 700, true).keyboard).toBe(false);
  });
  it("is short on a low landscape screen with the keyboard", () => {
    expect(keyboardState(390, 150, true)).toEqual({ keyboard: true, short: true });
    expect(keyboardState(390, 390, false).short).toBe(false);
  });
  it("keeps the header on a small landscape phone without keyboard", () => {
    expect(keyboardState(280, 280, false).short).toBe(false);
    expect(keyboardState(280, 280, true).short).toBe(false);
  });
});
