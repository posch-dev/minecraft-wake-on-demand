import { describe, expect, it } from "vitest";

import type { Dashboard } from "./dashboard";
import { fieldHash, paletteItems, quickKeys, score, type PaletteData } from "./palette";

const pages = [{ id: "server", label: "Server" }];
const data: PaletteData = { settings: [{ page: "server", id: "version", label: "Version", group: "Properties" }], actions: [{ id: "wake", label: "Wake now" }, { id: "wake-resume", label: "Resume wake" }] };
const view = (extra: Partial<Dashboard["status"]> = {}) => ({ status: extra, locked: { wake: "only while the server is asleep" }, hold_choices: { "1 h": 60 } }) as unknown as Dashboard;

describe("score", () => {
  const rank = (q: string, items: [string, string[]][]) =>
    items.map(([v, k]) => ({ v, s: score(v, q, k) })).filter((x) => x.s > 0).sort((a, b) => b.s - a.s).map((x) => x.v);
  it("pvp finds only pvp", () => {
    expect(rank("pvp", [["action:sleep", ["Put server to sleep"]], ["setting:game-settings:pvp", ["PVP", "Game settings"]]])).toEqual(["setting:game-settings:pvp"]);
  });
  it("a player beats a loose setting", () => {
    expect(rank("Gronkh", [["setting:s:kick", ["Kick when idle"]], ["player:Gronkh", ["Gronkh"]]])).toEqual(["player:Gronkh"]);
  });
  it("creative skips chat reports, name before keyword, worlds before settings", () => {
    expect(rank("creative", [["setting:s:chat", ["Chat reports", "Game settings"]], ["setting:s:gm", ["Default gamemode", "creative"]], ["world:Creative", ["Creative"]]])).toEqual(["world:Creative", "setting:s:gm"]);
  });
});

describe("paletteItems", () => {
  it("lists pages, actions and settings", () => {
    const items = paletteItems(data, view(), pages, 0);
    expect(items.map((i) => i.key)).toEqual(["page:server", "action:wake", "action:wake-suspend/60", "setting:server:version"]);
    expect(items[3]).toMatchObject({ hint: "Properties", keywords: ["Properties", "Server"] });
  });

  it("locks an action with the reason of the dashboard", () => {
    expect(paletteItems(data, view(), pages, 0).find((i) => i.id === "wake")?.locked).toBe("only while the server is asleep");
  });

  it("offers resume instead of the holds while wake is held", () => {
    const keys = paletteItems(data, view({ wake_suspended_until: "2026-12-11T20:00:00Z" }), pages, Date.parse("2026-12-11T19:00:00Z")).map((i) => i.key);
    expect(keys).toContain("action:wake-resume");
    expect(keys).not.toContain("action:wake-suspend/60");
  });

  it("sends a per-world setting to Game settings", () => {
    const id = "gameplay:pvp";
    const d: PaletteData = { settings: [{ page: "server", id, label: "x", group: "", game: true }], actions: [] };
    expect(paletteItems(d, null, [{ id: "game-settings", label: "Game settings" }], 0).find((i) => i.kind === "setting")).toMatchObject({ page: "game-settings", hint: "Game settings" });
    d.settings[0].game = false;
    expect(paletteItems(d, null, [{ id: "server", label: "Server" }], 0).find((i) => i.kind === "setting")?.page).toBe("server");
  });

  it("shows sleep only with auto sleep and picks the quick power button", () => {
    const d: PaletteData = { settings: [], actions: [{ id: "wake", label: "Wake" }, { id: "sleep", label: "Sleep" }] };
    const v = (auto: boolean, wake?: string) => ({ status: {}, locked: wake ? { wake } : {}, auto_sleep: auto, hold_choices: {} }) as unknown as Dashboard;
    expect(paletteItems(d, v(false), pages, 0).some((i) => i.id === "sleep")).toBe(false);
    expect(quickKeys(paletteItems(d, v(true, "awake"), pages, 0))).toEqual(["action:sleep"]);
    expect(quickKeys(paletteItems(d, v(true), pages, 0))).toEqual(["action:wake"]);
  });

  it("builds the jump link", () => {
    expect(fieldHash("server", "max-players")).toBe("#/server?field=max-players");
  });
});
