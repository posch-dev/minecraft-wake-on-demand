// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";

import { endUninstall, type Uninstall } from "@/lib/uninstall";

import { UninstallCard } from "./UninstallCard";
import { UninstallEnd } from "./UninstallEnd";

const idle: Uninstall = { ok: true, phase: "idle", server_done: false, steps: [], backups: {} };
const plan: Uninstall = { ...idle, word: "uninstall", server_plan: ["delete world survival", "keep backup survival /b/s.tar.gz"], device_plan: ["delete service mcwod"] };
const calls: string[] = [];
let reply: (path: string) => Uninstall;
let auth = true;
let postFails: Error | Uninstall | null = null;

vi.mock("@/lib/auth", () => ({ useAuth: () => ({ has_password: auth }) }));
vi.mock("@/lib/api", () => ({
  ApiError: class extends Error {
    constructor(
      public status: number,
      message: string,
    ) {
      super(message);
    }
  },
  api: {
    get: async (p: string) => (calls.push("GET " + p), reply(p)),
    post: async (p: string, b: unknown) => (calls.push("POST " + p + " " + JSON.stringify(b)), postFails instanceof Error ? Promise.reject(postFails) : postFails ?? { ...idle, phase: "server", steps: ["Connecting to the server PC"] }),
  },
}));
vi.mock("@/lib/uninstall", async (orig) => ({ ...(await orig<typeof import("@/lib/uninstall")>()), endUninstall: vi.fn() }));

let root: Root;
beforeEach(() => {
  vi.stubGlobal("IS_REACT_ACT_ENVIRONMENT", true);
  calls.length = 0;
  auth = true;
  postFails = null;
  reply = (p) => (p === "/uninstall" ? plan : idle);
  root = createRoot(document.body.appendChild(document.createElement("div")));
});
afterEach(() => {
  act(() => root.unmount());
  document.body.replaceChildren();
  vi.unstubAllGlobals();
});

const alerts = () => [...document.querySelectorAll("[role=alert]")].map((a) => a.textContent).filter(Boolean).join("|");
const text = () => document.body.textContent ?? "";
const click = (label: string) => act(async () => void [...document.querySelectorAll("button")].find((b) => b.textContent?.trim() === label)!.click());
const type = (label: string, value: string) =>
  act(async () => {
    const input = [...document.querySelectorAll("label")].find((l) => l.textContent?.includes(label))!.closest("div")!.parentElement!.querySelector("input")!;
    Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, "value")!.set!.call(input, value);
    input.dispatchEvent(new Event("input", { bubbles: true }));
  });

it("asks the server PC only when the dialog opens, then needs word and password", async () => {
  await act(async () => root.render(<UninstallCard />));
  expect(calls).toEqual(["GET /uninstall/status"]);

  await click("Uninstall McWOD...");
  expect(text()).toContain("world survival");
  expect(text()).toContain("backup survival /b/s.tar.gz");
  expect(text()).toContain("fresh backup before anything is deleted, that can take a while");
  const go = () => [...document.querySelectorAll("button")].find((b) => b.textContent === "Uninstall")!;
  expect(go().hasAttribute("data-disabled")).toBe(true);

  await type("Type uninstall", "uninstall");
  await type("Web password", "Gronkh is the best");
  expect(go().hasAttribute("data-disabled")).toBe(false);
  await click("Uninstall");
  expect(calls.at(-1)).toBe('POST /uninstall {"word":"uninstall","password":"Gronkh is the best"}');
  expect(text()).toContain("Connecting to the server PC");
});

it("shows what is gone after a failure", async () => {
  reply = () => ({ ...idle, phase: "failed", server_done: true, reason: "no ssh", steps: ["The server PC is done"] });
  await act(async () => root.render(<UninstallCard />));
  expect(text()).toContain("Stopped: no ssh. The server PC is clean. This device is not.");
});

it("hands over to the end page once the device part runs", async () => {
  reply = () => ({ ...idle, phase: "device", server_done: true });
  await act(async () => root.render(<UninstallCard />));
  expect(endUninstall).toHaveBeenCalled();
});

it("end page names the backups and the manual step", async () => {
  await act(async () => root.render(<UninstallEnd reply={{ ...idle, phase: "manual", backups: { survival: "/b/s.tar.gz" }, manual: "run on the device: sudo mcwod uninstall", steps: ["The server PC is done"] }} />));
  expect(text()).toContain("survival");
  expect(text()).toContain("/b/s.tar.gz");
  expect(text()).toContain("sudo mcwod uninstall");
  expect([...document.querySelectorAll("h2")].map((h) => h.textContent)).toContain("Steps");
});

async function fillAndGo(password?: string) {
  await act(async () => root.render(<UninstallCard />));
  await click("Uninstall McWOD...");
  await type("Type uninstall", "uninstall");
  if (password) await type("Web password", password);
  await click("Uninstall");
}

it("puts a refused password at the password field", async () => {
  const { ApiError } = await import("@/lib/api");
  postFails = new ApiError(403, "Wrong password.");
  await fillAndGo("Zombey");
  expect(alerts()).toBe("Wrong password.");
  expect(document.body.textContent).toContain("Web password");
});

it("shows any other failure in the dialog, also without a password field", async () => {
  auth = false;
  postFails = { ...idle, ok: false, error: "wait for the backup" };
  await fillAndGo();
  expect(alerts()).toBe("wait for the backup");

  postFails = new TypeError("Failed to fetch");
  await click("Uninstall");
  expect(alerts()).toBe("McWOD does not answer.");
});

it("puts a wrong word at the word field", async () => {
  postFails = { ...idle, ok: false, error: "type uninstall to confirm" };
  await fillAndGo("Gronkh is the best");
  expect(alerts()).toBe("type uninstall to confirm");
});

it("says already clean when the server PC is done", async () => {
  reply = (p) => (p === "/uninstall" ? { ...plan, server_done: true, server_plan: [] } : idle);
  await act(async () => root.render(<UninstallCard />));
  await click("Uninstall McWOD...");
  expect(text()).toContain("Already clean.");
  expect(text()).toContain("service mcwod");
  expect(text()).not.toContain("delete service mcwod");
});
