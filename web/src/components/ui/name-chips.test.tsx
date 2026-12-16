// @vitest-environment happy-dom
import { act, useState } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";

import { NameChips } from "./name-chips";

let root: Root;
const names = () => [...document.querySelectorAll("button")].map((b) => b.getAttribute("aria-label")!.replace("Remove ", ""));

function Field() {
  const [list, setList] = useState(["Gronkh"]);
  return <NameChips label="Players" names={list} onChange={setList} />;
}

const roster = (players: unknown[]) => vi.fn(async () => new Response(JSON.stringify({ players, worlds: [], wake_listed: false }), { headers: { "content-type": "application/json" } }));
const input = () => document.querySelector("input")!;
const type = (value: string) =>
  act(() => {
    Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, "value")!.set!.call(input(), value);
    input().dispatchEvent(new Event("input", { bubbles: true }));
  });
const press = (key: string) => act(() => void input().dispatchEvent(new KeyboardEvent("keydown", { key, bubbles: true })));

beforeEach(() => {
  vi.stubGlobal("IS_REACT_ACT_ENVIRONMENT", true);
  vi.stubGlobal("fetch", roster([]));
  vi.stubGlobal("EventSource", class { addEventListener() {} close() {} });
  root = createRoot(document.body.appendChild(document.createElement("div")));
  act(() => root.render(<Field />));
});

afterEach(() => {
  act(() => root.unmount());
  document.body.replaceChildren();
  vi.unstubAllGlobals();
});

it("adds with Enter, a pasted list at once, and nobody twice", () => {
  type("Notch");
  press("Enter");
  type("gronkh, Paluten Zombey");
  expect(names()).toEqual(["Gronkh", "Notch", "Paluten", "Zombey"]);
});

it("keeps what is no name in the field and says why", () => {
  type("Dner, not-a-name");
  expect(names()).toEqual(["Gronkh", "Dner"]);
  expect(input().value).toBe("not-a-name");
  expect(document.querySelector("[role=alert]")).not.toBeNull();
});

it("shows the head of a known player who is not online", async () => {
  vi.stubGlobal("fetch", roster([{ name: "gronkh", uuid: "u-1" }]));
  act(() => root.unmount());
  root = createRoot(document.body.appendChild(document.createElement("div")));
  await act(async () => root.render(<Field />));
  expect(document.querySelector("img")?.getAttribute("src")).toBe("/api/heads/u-1");
});

it("takes the last one off with Backspace in the empty field", () => {
  press("Backspace");
  expect(names()).toEqual([]);
});
