import { describe, expect, it } from "vitest";

import type { Field } from "./settingsForm";
import { allSettings } from "@/data/gameSettings";
import { changesOf, saveTarget, movedField, rowOf, show, unlisted, visible, withEdit, type WorldState } from "./worldSettings";

const field = (id: string, value: string, more: Partial<Field> = {}): Field => ({ id, group: "g", kind: "text", label: id, value, restart: false, ...more });

// a world page
const world = (): WorldState => ({
  worlds: [],
  world: { id: "Survival", name: "Survival" },
  error: null,
  edits: {},
  fields: Object.fromEntries(
    [
      field("difficulty", "hard", { restart: true }),
      field("gamemode", "survival", { restart: true }),
      field("view-distance", "8", { waiting: true, live: "10" }),
    ].map((f) => [f.id, f]),
  ),
});

describe("a per-world field the layout does not know", () => {
  it("is listed for Advanced, known and non-world fields are not", () => {
    const s = { ...world(), fields: { difficulty: field("difficulty", "hard", { game: true }), "rule-x": field("rule-x", "true", { game: true, kind: "check" }), motd: field("motd", "hi") } };
    expect(unlisted(s).map((x) => [x.id, x.kind])).toEqual([["rule-x", "switch"]]);
  });
});

describe("an edit of an unlisted field", () => {
  it("counts as a change", () => {
    const s = withEdit({ ...world(), fields: { "rule-x": field("rule-x", "true", { game: true, kind: "check", label: "Rule X" }) } }, "rule-x", "false");
    expect(changesOf(s)).toEqual(["Rule X: On -> Off"]);
  });
});

describe("an old server link", () => {
  const fields = [field("gameplay:pvp", "true", { game: true }), field("version", "1.21")];
  it("finds the moved field, with or without the prefix", () => {
    expect(movedField(fields, "pvp")?.id).toBe("gameplay:pvp");
    expect(movedField(fields, "gameplay:pvp")?.id).toBe("gameplay:pvp");
    expect(movedField(fields, "version")).toBeUndefined();
    expect(movedField(fields, null)).toBeUndefined();
  });
});

describe("a row", () => {
  it("shows the saved and the waiting value of the server", () => {
    expect(rowOf(world(), "difficulty")).toMatchObject({ value: "hard", unsaved: false });
    expect(rowOf(world(), "view-distance")).toMatchObject({ waiting: true, live: "10" });
  });

  it("keeps only the settings the server has", () => {
    expect(visible(world(), [{ id: "gamemode" }, { id: "pvp" }] as never)).toEqual([{ id: "gamemode" }]);
  });
});

describe("an edit", () => {
  it("is gone when the saved value is back", () => {
    const s = withEdit(world(), "gamemode", "creative");
    expect(rowOf(s, "gamemode")).toMatchObject({ value: "creative", unsaved: true });
    expect(withEdit(s, "gamemode", "survival").edits).toEqual({});
  });
});

describe("saving", () => {
  it("names the old and the new value", () => {
    expect(changesOf(withEdit(world(), "difficulty", "easy"))).toEqual(["Difficulty: Hard -> Easy"]);
  });
});

describe("the watchdog in seconds", () => {
  const dog = allSettings.find((s) => s.id === "max-tick-time")!;

  it("shows the stored ms as s, also a crooked value", () => {
    expect(show(dog, "60000")).toBe("60 s");
    expect(show(dog, "1500")).toBe("1.5 s");
  });

  it("does not change the value by showing it", () => {
    const s = { ...world(), fields: { "max-tick-time": field("max-tick-time", "1500") } };
    show(dog, "1500");
    expect(rowOf(s, "max-tick-time").value).toBe("1500");
    expect(changesOf(s)).toEqual([]);
  });
});

describe("saveTarget", () => {
  it("names nobody with a single world, else the world", () => {
    const w = { id: "Survival", name: "Survival" };
    expect(saveTarget({ worlds: [w], world: w })).toBeUndefined();
    expect(saveTarget({ worlds: [w, { id: "Creative", name: "Creative" }], world: w })).toBe("Survival");
    const sky = { id: "Sky_Islands", name: "Sky_Islands" };
    expect(saveTarget({ worlds: [w, sky], world: sky })).toBe("Sky Islands");
  });
});
