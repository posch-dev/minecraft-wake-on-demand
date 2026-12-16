import { expect, it } from "vitest";

import { bestVariant, initials, pickerGroups, type WorldItem } from "./worldItems";

const item = (id: string, group: string, family?: string): WorldItem => ({ id, label: id.replaceAll("_", " "), group, family, texture: true });
const items = [item("iron_sword", "Weapons", "Sword"), item("golden_sword", "Weapons", "Sword"), item("iron_axe", "Weapons", "Axe"), item("bow", "More"), item("golden_apple", "Food")];
const ids = (search: string) => pickerGroups(items, search).map((g) => [g.title, ...g.tiles.map((t) => (t.family ? t.family + ":" : "") + t.items.map((i) => i.id).join("+"))]);

it("puts the variants of one thing into one field", () => {
  expect(ids("")).toEqual([
    ["Weapons", "Sword:iron_sword+golden_sword", "Axe:iron_axe"],
    ["More", "bow"],
    ["Food", "golden_apple"],
  ]);
});

it("shows every hit of a search on its own", () => {
  expect(ids("gold")).toEqual([
    ["Weapons", "golden_sword"],
    ["Food", "golden_apple"],
  ]);
  expect(ids("SWORD iron")).toEqual([["Weapons", "iron_sword"]]);
  expect(ids("dirt")).toEqual([]);
});

it("makes two letters of a world name", () => {
  expect(["survival", "Old Season", "old-season_2", "x", "_"].map(initials)).toEqual(["SU", "OS", "OS", "X", "?"]);
});

it("shows diamond on a closed family, else the best material, else the first", () => {
  const pick = (...n: string[]) => bestVariant(n.map((i) => item(i, "g", "f"))).id;
  expect(pick("iron_sword", "diamond_sword", "netherite_sword")).toBe("diamond_sword");
  expect(pick("iron_sword", "netherite_sword")).toBe("netherite_sword");
  expect(pick("iron_sword", "diamond_sword", "golden_sword")).toBe("diamond_sword");
  expect(pick("iron_axe", "golden_axe", "wooden_axe")).toBe("golden_axe");
  expect(pick("stone_axe", "wooden_axe")).toBe("stone_axe");
});
