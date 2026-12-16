import { describe, expect, it } from "vitest";

import type { Field } from "./settingsForm";
import { arrange, restartText } from "./settingsLayout";

const field = (id: string, group: string, restart = true): Field => ({ id, group, kind: "check", label: id.toUpperCase(), value: "", restart });
const groups = [{ id: "a", title: "A" }, { id: "b", title: "B" }, { id: "c", title: "C", note: "Could not read" }, { id: "d", title: "D" }];
const fields = [field("a1", "a"), field("a2", "a"), field("a3", "a"), field("b1", "b"), field("b2", "b")];
const ids = (list: { id: string; fields: Field[] }[]) => list.map((s) => [s.id, ...s.fields.map((f) => f.id)]);

describe("arrange", () => {
  it("puts the named groups and fields first, the rest keeps its order", () => {
    expect(ids(arrange(groups, fields, { first: ["b", "a3"] }).cards)).toEqual([["b", "b1", "b2"], ["a", "a3", "a1", "a2"], ["c"]]);
  });

  it("moves single fields and whole groups to Advanced and loses none", () => {
    const { cards, advanced } = arrange(groups, fields, { advanced: ["a2", "b"] });
    expect(ids(cards)).toEqual([["a", "a1", "a3"], ["c"]]);
    expect(ids(advanced)).toEqual([["a", "a2"], ["b", "b1", "b2"]]);
  });
});

describe("a group whose fields moved elsewhere", () => {
  it("loses its card, the note stays only when the server sent no field", () => {
    expect(ids(arrange(groups, fields, {}).cards).map((c) => c[0])).toContain("c");
    expect(ids(arrange(groups, fields, {}, [...fields, field("c1", "c")]).cards).map((c) => c[0])).not.toContain("c");
  });
});

describe("titles", () => {
  it("renames a group for this page only", () => {
    expect(arrange(groups, fields, { titles: { a: "Plan" } }).cards.map((s) => s.title)).toEqual(["Plan", "B", "C"]);
  });
});

describe("restart line", () => {
  it("names nothing when all wait, else the fewer ones", () => {
    const now = field("x", "a", false);
    expect(restartText(fields)).toBe("Applies after restart");
    expect(restartText([now])).toBeNull();
    expect(restartText([...fields, now], "McWOD")).toBe("Applies after a McWOD restart, except X");
    expect(restartText([fields[0], now, now])).toBe("Applies after restart: A1");
  });
});
