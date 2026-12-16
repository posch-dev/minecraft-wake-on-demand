// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";

import { Modal } from "@/components/ui/modal";

import { Palette } from "./Palette";

vi.mock("@/lib/live", async (orig) => ({ ...(await orig<object>()), useDashboard: () => ({ view: null, live: false }) }));
vi.mock("@/lib/api", async (orig) => ({ ...(await orig<object>()), api: { get: () => new Promise(() => {}) } }));

let root: Root;
const dialogs = () => [...document.querySelectorAll('[role="dialog"]')].map((d) => (d.textContent?.includes("Under") ? "under" : "palette") + (d.hasAttribute("data-covered") ? "#covered" : ""));
const ctrlK = () => act(() => void dispatchEvent(new KeyboardEvent("keydown", { key: "k", ctrlKey: true })));

beforeEach(() => {
  vi.stubGlobal("IS_REACT_ACT_ENVIRONMENT", true);
  root = createRoot(document.body.appendChild(document.createElement("div")));
});
afterEach(() => {
  act(() => root.unmount());
  document.body.replaceChildren();
  vi.unstubAllGlobals();
});

it("Ctrl K over an open popup hides it until the palette is shut", async () => {
  act(() =>
    root.render(
      <>
        <Modal open title="Under" onClose={() => {}}>
          <input />
        </Modal>
        <Palette />
      </>,
    ),
  );
  expect(dialogs()).toEqual(["under"]);
  ctrlK();
  expect(dialogs()).toEqual(["under#covered", "palette"]);
  ctrlK();
  expect(dialogs()[0]).toBe("under#covered"); // still covered while the palette fades out
  await act(() => new Promise((r) => setTimeout(r, 450)));
  expect(dialogs().filter((d) => d.startsWith("under"))).toEqual(["under"]);
});
