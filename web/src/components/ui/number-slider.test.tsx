// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";

import { rangeHint } from "@/lib/rangeHint";
import { NumberSlider } from "./number-slider";

let root: Root;
beforeEach(() => {
  vi.stubGlobal("IS_REACT_ACT_ENVIRONMENT", true);
  root = createRoot(document.body.appendChild(document.createElement("div")));
  act(() => root.render(<NumberSlider label="View distance" value={10} min={2} max={32} onChange={() => {}} />));
});
afterEach(() => {
  act(() => root.unmount());
  document.body.replaceChildren();
  vi.unstubAllGlobals();
});

const type = (v: string) =>
  act(() => {
    const input = document.querySelector<HTMLInputElement>("input[type=text]")!;
    Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, "value")!.set!.call(input, v);
    input.dispatchEvent(new Event("input", { bubbles: true }));
  });

it("names the limit for a typed number outside the range, until a valid one", () => {
  type("99");
  expect(document.body.textContent).toContain("Highest is 32.");
  type("1");
  expect(document.body.textContent).toContain("Lowest is 2.");
  type("12");
  expect(document.body.textContent).not.toContain("is ");
});

it("has no hint for empty text", () => expect(rangeHint("", 2, 32)).toBeUndefined());
