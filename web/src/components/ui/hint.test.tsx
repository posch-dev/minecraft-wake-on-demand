// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";

import { Hint } from "./hint";

let root: Root;
const show = (wraps?: "button") =>
  act(() =>
    root.render(
      <Hint short="Deletes it" wraps={wraps}>
        <button type="button">Delete</button>
      </Hint>,
    ),
  );
const press = () => act(() => document.querySelector("button")!.click());

beforeEach(() => {
  vi.stubGlobal("IS_REACT_ACT_ENVIRONMENT", true);
  root = createRoot(document.body.appendChild(document.createElement("div")));
});

afterEach(() => {
  act(() => root.unmount());
  document.body.replaceChildren();
  vi.unstubAllGlobals();
});

it("stays shut when the working button inside is pressed", () => {
  show("button");
  press();
  expect(document.body.textContent).not.toContain("Deletes it");
});

it("opens on a press of anything else", () => {
  show();
  press();
  expect(document.body.textContent).toContain("Deletes it");
});
