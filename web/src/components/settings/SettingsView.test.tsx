// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { mayLeave } from "@/lib/leaveGuard";
import { useSettingsForm, type Check } from "@/lib/settingsForm";

import { SettingsView } from "./SettingsView";

const ok: Check = { changes: ["Message: hi -> yo"], warnings: [], field_warnings: {}, locks: {}, errors: {}, restart: false };
let root: Root;
let answers: Record<string, (body: unknown) => unknown>;

const field = (id: string, label: string, value: string) => ({ id, label, value, group: "g", kind: "text", restart: false });
const page = (motd: string) => ({ ready: true, world: "survival", running: false, groups: [{ id: "g", title: "General" }], fields: [field("motd", "Message", motd), field("pack", "Resource pack", "")] });

function Page() {
  const form = useSettingsForm("/server");
  return <SettingsView form={form} fields={form.page?.fields ?? []} running={false} />;
}

function Staged() {
  const form = useSettingsForm("/server", undefined, { labels: ["Icon while asleep"], drop() {}, commit: async () => null });
  return <SettingsView form={form} fields={form.page?.fields ?? []} running={false} />;
}

const settle = () => act(() => new Promise((r) => setTimeout(r)));
const text = () => document.body.textContent;
const input = (label: string) => document.querySelector<HTMLInputElement>(`input[aria-label="${label}"]`)!;

async function click(name: string) {
  const button = [...document.querySelectorAll("button")].find((b) => b.textContent?.trim() === name);
  if (!button) throw new Error("no button " + name + " in: " + text());
  act(() => button.click());
  await settle();
}

async function type(label: string, value: string) {
  act(() => {
    Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, "value")!.set!.call(input(label), value);
    input(label).dispatchEvent(new Event("input", { bubbles: true }));
  });
  await settle();
}

beforeEach(async () => {
  answers = {
    "GET /api/server": () => page("hi"),
    "POST /api/server/check": () => ok,
  };
  vi.stubGlobal("IS_REACT_ACT_ENVIRONMENT", true);
  vi.stubGlobal("EventSource", class { addEventListener() {} close() {} });
  vi.stubGlobal("fetch", async (path: string, init: { method: string; body?: string }) => {
    const reply = await answers[init.method + " " + path](init.body && JSON.parse(init.body));
    return reply instanceof Response ? reply : new Response(JSON.stringify(reply));
  });
  root = createRoot(document.body.appendChild(document.createElement("div")));
  act(() => root.render(<Page />));
  await settle();
});

afterEach(() => {
  act(() => root.unmount());
  document.body.replaceChildren();
  vi.unstubAllGlobals();
});

it("counts a pending image although the server check does not know it", async () => {
  act(() => root.render(<Staged />));
  await settle();
  await new Promise((r) => setTimeout(r, 700));
  await settle();
  expect(text()).toContain("2 unsaved");
  expect([...document.querySelectorAll("button")].find((b) => b.textContent === "Save")?.disabled).toBe(false);
});

it("says why Backup now was refused before a risky change", async () => {
  answers["POST /api/server/check"] = () => ({ ...ok, warnings: ["Back up first"], backup_note: "No backup yet." });
  answers["POST /api/actions/backup-now"] = () => ({ ok: false, error: "a backup is running already" });
  await type("Message", "yo");
  await click("Save");
  await click("Yes");
  await click("Backup now");
  expect(text()).toContain("a backup is running already");
  expect(text()).not.toContain("Backup started");
});

it("saves only what the dialog shows, what was typed while checking stays unsaved", async () => {
  let checked = () => {};
  const saved: unknown[] = [];
  await type("Message", "yo");
  answers["POST /api/server/check"] = () => new Promise((r) => (checked = () => r(ok)));
  await click("Save");
  const shown = checked;
  await type("Message", "yo all");
  await type("Resource pack", "http://example.com/pack.zip");
  shown();
  await settle();
  answers["POST /api/server/check"] = () => ({ ...ok, changes: ["two", "more"] });
  answers["POST /api/server/save"] = (body) => (saved.push(body), new Response(null, { status: 204 }));
  answers["GET /api/server"] = () => page("yo");
  await click("Yes");
  expect(saved).toEqual([{ values: { motd: "yo" }, loaded: { motd: "hi" }, restart: false, accept_addons: true }]);
  expect(input("Message").value).toBe("yo all");
  expect(input("Resource pack").value).toBe("http://example.com/pack.zip");
  expect(text()).toContain("2 unsaved changes");
});

it("asks nothing after Cancel while checking", async () => {
  let answer = () => {};
  await type("Message", "yo");
  answers["POST /api/server/check"] = () => new Promise((r) => (answer = () => r(ok)));
  await click("Save");
  await click("Cancel");
  answer();
  await settle();
  expect(text()).not.toMatch(/Save \d+ change/);
});

describe("leaving with Yes", () => {
  const left = vi.fn();
  // like App: the guard is asked again when the new hash is set, and setting it returns a string
  const go = (): unknown => (mayLeave(go) && left(), "#/log");

  beforeEach(async () => {
    left.mockClear();
    answers["POST /api/server/save"] = () => new Response(null, { status: 204 });
    await type("Message", "yo");
    act(() => void go());
    await settle();
    expect(text()).toContain("No, discard");
  });

  it("saves, then goes to the picked page without a second question", async () => {
    answers["GET /api/server"] = () => page("yo");
    await click("Yes");
    expect(left).toHaveBeenCalledOnce();
    expect(text()).not.toMatch(/Save \d+ change/);
  });

  it("goes too when McWOD is down for its restart after the save", async () => {
    answers["GET /api/server"] = () => new Response("", { status: 502 });
    await click("Yes");
    expect(left).toHaveBeenCalledOnce();
  });

  it("stays with the reason when the save fails", async () => {
    answers["POST /api/server/save"] = () => new Response("wait for the backup", { status: 409 });
    await click("Yes");
    expect(left).not.toHaveBeenCalled();
    expect(text()).toContain("wait for the backup");
    expect(input("Message").value).toBe("yo");
  });

  it("asks again about what was typed while checking", async () => {
    await type("Resource pack", "http://example.com/pack.zip");
    answers["GET /api/server"] = () => page("yo");
    await click("Yes");
    expect(left).not.toHaveBeenCalled();
    expect(text()).toContain("No, discard");
  });
});
