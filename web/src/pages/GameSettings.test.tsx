// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";

import { mayLeave } from "@/lib/leaveGuard";
import type { Check } from "@/lib/settingsForm";
import { dropEdits, editSetting, restartWorldState } from "@/lib/worldSettings";

import { GameSettings } from "./GameSettings";

const ok: Check = { changes: [], warnings: [], field_warnings: {}, locks: {}, errors: {}, restart: false };
const broken: Check = { ...ok, warnings: ["Type: may break the world", "Plugins and mods that will not be loaded any more: FreedomChat.jar"], addons: true };
const field = (id: string, label: string, value: string, kind = "text") => ({ id, label, value, group: "g", kind, restart: false, game: true });
const page = { ready: true, world: "Notchland", running: false, groups: [], fields: [field("type", "Type", "Paper", "choice"), field("view-distance", "View distance", "10", "number")] };

let root: Root;
let checks: Record<string, unknown>[];
let saved: Record<string, unknown>[];
let check: () => unknown;

const settle = () => act(() => new Promise((r) => setTimeout(r)));
const text = () => document.body.textContent;
const buttons = (name: string) => [...document.querySelectorAll("button")].filter((b) => b.textContent?.trim().startsWith(name));
const edit = async (id: string, value: string) => {
  act(() => editSetting(id, value));
  await settle();
};

async function click(name: string) {
  if (!buttons(name)[0]) throw new Error("no button " + name + " in: " + text());
  act(() => buttons(name)[0].click());
  await settle();
}

beforeEach(async () => {
  checks = [];
  saved = [];
  check = () => ok;
  vi.stubGlobal("IS_REACT_ACT_ENVIRONMENT", true);
  vi.stubGlobal("EventSource", class { addEventListener() {} close() {} });
  vi.stubGlobal("fetch", async (path: string, init: { method: string; body?: string }) => {
    const body = init.body && JSON.parse(init.body);
    if (path === "/api/server/save") return (saved.push(body), new Response(null, { status: 204 }));
    if (path === "/api/server/check") return (checks.push(body), new Response(JSON.stringify(await check())));
    if (path === "/api/worlds") return new Response(JSON.stringify({ worlds: [{ name: "Notchland", selected: true }, { name: "Dner" }] }));
    return new Response(JSON.stringify(path.startsWith("/api/server/versions") ? [] : page));
  });
  restartWorldState();
  root = createRoot(document.body.appendChild(document.createElement("div")));
  act(() => root.render(<GameSettings />));
  await settle();
});

afterEach(() => {
  act(() => (dropEdits(), root.unmount()));
  document.body.replaceChildren();
  vi.unstubAllGlobals();
});

it("shows the warnings of the server and accepts the add-ons only after the yes", async () => {
  check = () => broken;
  await edit("type", "Fabric");
  await click("Save");
  await click("Yes");
  expect(text()).toContain("FreedomChat.jar");
  await click("No");
  expect(saved).toEqual([]);
  await click("Save");
  await click("Yes");
  await click("Yes");
  expect(saved).toEqual([{ values: { type: "Fabric" }, loaded: { type: "Paper" }, world: "Notchland", restart: false, accept_addons: true }]);
  expect(checks[0].world).toBe("Notchland");
});

it("does not accept add-ons nobody was shown", async () => {
  await edit("view-distance", "12");
  await click("Save");
  await click("Yes");
  expect(saved).toMatchObject([{ values: { "view-distance": "12" }, accept_addons: false }]);
});

it("saves nothing when the check fails", async () => {
  check = () => Promise.reject(new TypeError("offline"));
  await edit("type", "Fabric");
  await click("Save");
  expect(text()).toContain("Could not check the changes.");
  expect(saved).toEqual([]);
});

it("shows a bad value at its field instead of the dialog", async () => {
  check = () => ({ ...ok, errors: { "view-distance": "3 to 32" } });
  await edit("view-distance", "99");
  await click("Save");
  expect(text()).toContain("3 to 32");
  expect(text()).not.toContain("Save 1 change");
  expect(buttons("Save")[0].disabled).toBe(true);
});

it("opens one dialog for a double click", async () => {
  const answers: (() => void)[] = [];
  check = () => new Promise((r) => answers.push(() => r(ok)));
  await edit("view-distance", "12");
  await click("Save");
  await click("Save");
  answers.forEach((a) => a());
  await settle();
  expect(text()!.split("Save 1 change").length - 1).toBe(1);
});

it("warns when leaving too", async () => {
  check = () => broken;
  const left = vi.fn();
  await edit("type", "Fabric");
  act(() => void mayLeave(left));
  await settle();
  await click("Yes");
  expect(text()).toContain("FreedomChat.jar");
  expect(left).not.toHaveBeenCalled();
  await click("Yes");
  expect(saved).toMatchObject([{ accept_addons: true }]);
  expect(left).toHaveBeenCalledOnce();
});
