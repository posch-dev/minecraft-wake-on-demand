// @vitest-environment happy-dom
import { act, useState } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";

import { Modal } from "./modal";

let root: Root;
const shown = (t: string) => {
  const el = [...document.querySelectorAll<HTMLElement>('[role="dialog"]')].find((d) => d.textContent?.includes(t));
  return !!el && !el.hasAttribute("data-covered");
};
const click = (label: string) => act(() => [...document.querySelectorAll("button")].find((b) => b.textContent === label || b.ariaLabel === label)!.click());

function Nested() {
  const [a, setA] = useState(true);
  const [b, setB] = useState(false);
  return (
    <>
      <Modal open={a} title="First" onClose={() => setA(false)}>
        <input defaultValue="typed" />
        <button onClick={() => setB(true)}>openB</button>
      </Modal>
      <Modal open={b} title="Second" onClose={() => setB(false)}>
        <button onClick={() => setB(false)}>closeB</button>
      </Modal>
    </>
  );
}

beforeEach(() => {
  vi.stubGlobal("IS_REACT_ACT_ENVIRONMENT", true);
  root = createRoot(document.body.appendChild(document.createElement("div")));
});
afterEach(() => {
  act(() => root.unmount());
  document.body.replaceChildren();
  vi.unstubAllGlobals();
});

const esc = () => act(() => void document.activeElement!.dispatchEvent(new KeyboardEvent("keydown", { key: "Escape", bubbles: true })));
const input = () => document.querySelector<HTMLInputElement>("input")!;

function InTree() {
  const [b, setB] = useState(false);
  return (
    <Modal open title="First" onClose={() => {}}>
      <input defaultValue="typed" />
      <button onClick={() => setB(true)}>openB</button>
      <Modal open={b} title="Second" onClose={() => setB(false)}>
        <button onClick={() => setB(false)}>closeB</button>
      </Modal>
    </Modal>
  );
}

it("same for a popup inside another one's tree", async () => {
  act(() => root.render(<InTree />));
  click("openB");
  expect(shown("Second")).toBe(true);
  expect(shown("First")).toBe(false);
  // a nested popup draws its own scrim (the parent's is hidden)
  expect(document.querySelectorAll('[class*="bg-scrim"]:not([data-covered])').length).toBe(1);
  click("closeB");
  await act(() => new Promise((r) => setTimeout(r, 450)));
  expect(shown("First")).toBe(true);
  expect(input().value).toBe("typed");
});

it("Esc closes only the newest, focus is back in the older one", async () => {
  act(() => root.render(<Nested />));
  act(() => [...document.querySelectorAll("button")].find((b) => b.textContent === "openB")!.focus());
  click("openB");
  await act(() => new Promise((r) => setTimeout(r, 100))); // focus moves into the new popup
  expect(document.activeElement!.closest('[role="dialog"]')?.textContent).toContain("Second");
  esc();
  await act(() => new Promise((r) => setTimeout(r, 300)));
  expect([...document.querySelectorAll('[role="dialog"]')].map((d) => d.textContent + (d.hasAttribute("data-covered") ? "#covered" : ""))).toEqual(["FirstopenB"]);
  expect(document.activeElement!.closest('[role="dialog"]')?.textContent ?? "none:" + document.activeElement!.tagName).toContain("First");
});

it("hides the older popup while a newer one is open, keeps its input, shows it again after", async () => {
  act(() => root.render(<Nested />));
  expect(shown("First")).toBe(true);
  click("openB");
  expect(shown("Second")).toBe(true);
  expect(shown("First")).toBe(false);
  expect(document.querySelector<HTMLInputElement>("input")!.value).toBe("typed");
  click("closeB");
  await act(() => new Promise((r) => setTimeout(r, 450)));
  expect(shown("First")).toBe(true);
  expect(document.querySelector<HTMLInputElement>("input")!.value).toBe("typed");
});
