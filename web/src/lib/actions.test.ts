import { describe, expect, it } from "vitest";

import { plan } from "./actions";

describe("plan", () => {
  it("asks before stopping with players on", () => {
    expect(plan("stop", { players: ["Gronkh"] })).toMatchObject({ action: "stop", ask: { yes: "Stop", danger: true, text: "1 player is online and gets disconnected." } });
    expect(plan("stop", { players: [] })).toEqual({ action: "stop" });
  });

  it("wakes with force after the question when a forced-off window runs", () => {
    expect(plan("wake", { forced_off_until: "22:00" })).toMatchObject({ action: "wake-force" });
    expect(plan("wake", {})).toEqual({ action: "wake" });
  });

  it("always asks before restarting McWOD", () => {
    expect(plan("restart-mcwod").ask?.text).toContain("The server keeps running");
  });

  it("asks before Update now, harder for a major version", () => {
    expect(plan("update-now", { update_version: "1.3.0" }).ask?.danger).toBeUndefined();
    expect(plan("update-now", { update_version: "2.0.0", update_major: true }).ask).toMatchObject({ danger: true, title: "Update to a new major version?" });
  });
});
