import { describe, expect, it } from "vitest";

import { revertLock, valueText, type SettingChange } from "./settingsHistory";

const entry = (patch: Partial<SettingChange>): SettingChange => ({ time: "", area: "mcwod", id: "idle", label: "Sleep after (min)", old: "10", new: "15", source: "web", secret: false, revertable: true, ...patch });

describe("settings history", () => {
  it("shows switches as on/off and empty as a mark", () => {
    expect([valueText("true"), valueText("false"), valueText(""), valueText(undefined), valueText("15")]).toEqual(["on", "off", "(empty)", "none", "15"]);
  });

  it("says why an entry cannot be put back", () => {
    expect(revertLock(entry({}))).toBeNull();
    expect(revertLock(entry({ secret: true, revertable: false }))).toMatch(/Secrets/);
    expect(revertLock(entry({ area: "webhooks", revertable: false }))).toMatch(/Webhooks page/);
    expect(revertLock(entry({ old: undefined, revertable: false }))).toMatch(/not set/);
  });
});
