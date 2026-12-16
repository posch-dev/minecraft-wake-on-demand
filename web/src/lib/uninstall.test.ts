import { expect, it } from "vitest";

import { goneText, running, splitPlan, type Uninstall } from "./uninstall";

const base: Uninstall = { ok: true, phase: "idle", server_done: false, steps: [], backups: {} };

it("splits the plan into what goes and what stays", () => {
  const p = splitPlan(["delete world survival", "keep backup survival /b/s.tar.gz", "stay folder /srv/x"]);
  expect(p.goes).toEqual(["delete world survival"]);
  expect(p.stays).toEqual(["keep backup survival /b/s.tar.gz", "stay folder /srv/x"]);
});

it("is running in the server and device phase only", () => {
  expect(["idle", "server", "device", "manual", "failed"].map((phase) => running({ ...base, phase }))).toEqual([false, true, true, false, false]);
});

it("says what is gone after a stop", () => {
  expect(goneText({ ...base, server_done: true })).toContain("server PC is clean");
  expect(goneText(base)).toBe("This device is not touched yet.");
});
