// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";

import type { Uninstall } from "@/lib/uninstall";

import { UninstallEnd } from "./UninstallEnd";

const device: Uninstall = { ok: true, phase: "device", server_done: true, steps: ["Connecting to the server PC", "The server PC is done"], backups: { survival: "/b/s.tar.gz" } };
let answer: () => Promise<Uninstall>;
let polls = 0;

vi.mock("@/lib/api", () => ({
  ApiError: class extends Error {
    constructor(
      public status: number,
      message: string,
    ) {
      super(message);
    }
  },
  api: { get: () => (polls++, answer()) },
}));

let root: Root;
beforeEach(() => {
  vi.useFakeTimers();
  vi.stubGlobal("IS_REACT_ACT_ENVIRONMENT", true);
  polls = 0;
  root = createRoot(document.body.appendChild(document.createElement("div")));
});
afterEach(() => {
  act(() => root.unmount());
  document.body.replaceChildren();
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

const text = () => document.body.textContent ?? "";
const tick = (ms = 2000) => act(async () => void (await vi.advanceTimersByTimeAsync(ms)));
const show = (r: Uninstall) => act(async () => root.render(<UninstallEnd reply={r} />));

it("says removing, not removed, while the device part runs", async () => {
  answer = async () => device;
  await show(device);
  await tick();
  expect(text()).toContain("Removing McWOD from this device...");
  expect(text()).not.toContain("McWOD is removed");
  expect(polls).toBe(1);
});

it("shows the reason and what is clean when the helper failed", async () => {
  answer = async () => ({ ...device, phase: "failed", reason: "the helper on this device does not answer" });
  await show(device);
  await tick();
  expect(text()).toContain("Stopped: the helper on this device does not answer. The server PC is clean. This device is not.");
  const before = polls;
  await tick(6000);
  expect(polls).toBe(before);
});

it("counts McWOD as gone after several silent polls, then never asks again", async () => {
  answer = () => Promise.reject(new TypeError("Failed to fetch"));
  await show(device);
  await tick(4000);
  expect(text()).toContain("Removing McWOD");
  await tick(2000);
  expect(text()).toContain("McWOD is removed");
  const before = polls;
  await tick(10000);
  expect(polls).toBe(before);
});

it("a proxy error counts as silence, a 401 does not", async () => {
  const { ApiError } = await import("@/lib/api");
  answer = () => Promise.reject(new ApiError(401, "Not logged in."));
  await show(device);
  await tick(10000);
  expect(text()).toContain("Removing McWOD");
  answer = () => Promise.reject(new ApiError(502, "Bad Gateway"));
  await tick(6000);
  expect(text()).toContain("McWOD is removed");
});

it("does not ask at all for the manual end", async () => {
  answer = async () => device;
  await show({ ...device, phase: "manual", manual: "run on the device: sudo mcwod uninstall" });
  await tick(10000);
  expect(polls).toBe(0);
  expect(text()).toContain("sudo mcwod uninstall");
});
