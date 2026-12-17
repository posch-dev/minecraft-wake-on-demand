import { expect, it } from "vitest";

import { lookTarget } from "@/lib/lookTarget";

const a = { id: "a", name: "Survival" };
const state = { worlds: [a, { id: "b", name: "Creative" }], world: a };

it("names the world, but not for edits that hold for all worlds", () => {
  expect(lookTarget(state, ["motd-online"])).toBe("Survival");
  expect(lookTarget(state, ["motd-online", "badge"])).toBeUndefined();
  expect(lookTarget(state, ["motd-mode"])).toBeUndefined();
  expect(lookTarget({ worlds: [a], world: a }, [])).toBeUndefined();
});
