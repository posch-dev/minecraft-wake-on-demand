import { expect, it } from "vitest";

import type { Dashboard } from "./dashboard";
import { headStatus } from "./headStatus";

const now = Date.parse("2026-12-12T12:00:00");
const view = (o: Partial<Dashboard>): Dashboard => ({ layout: "Idle", head: { text: "", tone: "Normal" }, warnings: [], tps_history: [], mspt_history: [], players: [], recent: [], auto_sleep: false, transfer: false, locked: {}, hold_choices: {}, ...o });

it("shows nothing without a live stream", () => {
  expect(headStatus(view({}), false, now)).toBeNull();
  expect(headStatus(null, true, now)).toBeNull();
});

it("online: players and TPS, a missing value drops out", () => {
  const online = view({ layout: "Online", status: { state: "online", players: ["Gronkh", "Notch"] }, max_players: 20 });
  expect(headStatus({ ...online, stats: { tps: 19.96 } }, true, now)).toMatchObject({ word: "Online", parts: ["2/20", "20.0 TPS"] });
  expect(headStatus({ ...online, max_players: undefined }, true, now)?.parts).toEqual(["2"]);
});

it("asleep: the last backup when there is one", () => {
  const asleep = view({ status: { state: "asleep" } });
  expect(headStatus(asleep, true, now)).toMatchObject({ word: "Asleep", parts: [] });
  expect(headStatus({ ...asleep, last_backup: "2026-12-12T08:46:00" }, true, now)?.parts).toEqual([expect.stringMatching(/^Last backup \d/)]);
});

it("transitions use the state word, restore and backup win", () => {
  expect(headStatus(view({ status: { state: "waking" } }), true, now)).toMatchObject({ word: "Waking", tone: "Warn" });
  expect(headStatus(view({ status: { state: "online", players: ["Gronkh"], backup_running: true } }), true, now)).toMatchObject({ word: "Backing up", parts: ["1"] });
  expect(headStatus(view({ status: { state: "asleep", restoring: true } }), true, now)?.word).toBe("Restoring");
});

it("McWOD down: its own headline without the symbol", () => {
  expect(headStatus(view({ layout: "Down", head: { text: "✗ McWOD is not running", tone: "Bad" } }), true, now)).toMatchObject({ word: "McWOD is not running", tone: "Bad" });
});
