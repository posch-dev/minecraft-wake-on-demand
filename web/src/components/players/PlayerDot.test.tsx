// @vitest-environment happy-dom
import { act } from "react";
import { createRoot } from "react-dom/client";
import { expect, it } from "vitest";

import { PlayerDot } from "./PlayerDot";

it("shows the head, falls back to the colour on 404, greys when offline", () => {
  (globalThis as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT = true;
  const el = document.createElement("div");
  const root = createRoot(el);
  act(() => root.render(<PlayerDot uuid="u1" color="#ff0000" />));
  expect(el.querySelector("img")?.getAttribute("src")).toBe("/api/heads/u1");
  act(() => el.querySelector("img")!.dispatchEvent(new Event("error")));
  expect(el.querySelector("img")).toBeNull();
  expect(el.querySelector("span")?.style.backgroundColor).not.toBe("");
  act(() => root.render(<PlayerDot color="#ff0000" offline />));
  expect(el.querySelector("span")?.className).toContain("grayscale");
  expect(el.querySelector("span")?.style.backgroundColor).toBe("");
  act(() => root.unmount());
});
