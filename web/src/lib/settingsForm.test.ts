import { describe, expect, it } from "vitest";

import { editsOf, withFresh, withSaved, type SettingsPage } from "./settingsForm";

const page = (values: Record<string, string>): SettingsPage => ({ ready: true, world: "world", running: false, groups: [], fields: Object.entries(values).map(([id, value]) => ({ id, group: "", kind: "text", label: id, value, restart: false })) });
const typed = (saved: Record<string, string>, edits: Record<string, string>) => {
  const s = withFresh(null, page(saved));
  return { ...s, values: { ...s.values, ...edits } };
};

describe("reload under edits", () => {
  it("keeps what was typed while loading, the rest is fresh", () => {
    const next = withFresh(typed({ slots: "20", motd: "hi" }, { slots: "50" }), page({ slots: "20", motd: "new" }));
    expect(next.values).toEqual({ slots: "50", motd: "new" });
  });

  it("keeps what was typed while saving, also back to the old value", () => {
    const sent = { slots: "50", motd: "hi" };
    const saved = page({ slots: "50", motd: "hi" });
    expect(withFresh(typed({ slots: "20", motd: "hi" }, { slots: "60" }), saved, sent).values.slots).toBe("60");
    expect(withFresh(typed({ slots: "20", motd: "hi" }, { slots: "20" }), saved, sent).values.slots).toBe("20");
  });

  it("takes the saved value for what was sent, also when the server changed it", () => {
    const next = withFresh(typed({ motd: "hi" }, { motd: "yo " }), page({ motd: "yo" }), { motd: "yo " });
    expect(next.values).toEqual({ motd: "yo" });
    expect(next.from).toEqual({ motd: "yo" });
  });

  it("drops an edit of a field that is gone", () => {
    expect(withFresh(typed({ rule: "1" }, { rule: "2" }), page({ motd: "hi" })).values).toEqual({ motd: "hi" });
  });
});

describe("a save that stopped on the way", () => {
  it("shows what went through as saved, the rest stays an edit", () => {
    const sent = { slots: "50", motd: "yo" };
    const next = withSaved(typed({ slots: "20", motd: "hi" }, sent), sent, ["slots"]);
    expect(next.page.fields.map((f) => f.value)).toEqual(["50", "hi"]);
    expect(editsOf(next)).toEqual({ values: { motd: "yo" }, loaded: { motd: "hi" } });
  });

  it("keeps what was typed while saving", () => {
    const next = withSaved(typed({ slots: "20" }, { slots: "60" }), { slots: "50" }, ["slots"]);
    expect(editsOf(next)).toEqual({ values: { slots: "60" }, loaded: { slots: "50" } });
  });
});

describe("what check and save send", () => {
  it("is only the edits with the values they came from", () => {
    expect(editsOf(typed({ slots: "20", motd: "hi" }, { motd: "yo" }))).toEqual({ values: { motd: "yo" }, loaded: { motd: "hi" } });
  });

  it("keeps the old base of a list typed on while saving", () => {
    const sent = { hosts: "a, c" };
    const next = withFresh(typed({ hosts: "a, b" }, { hosts: "a, c, d" }), page({ hosts: "a, web, c" }), sent);
    expect(editsOf(next)).toEqual({ values: { hosts: "a, c, d" }, loaded: sent });
  });
});
