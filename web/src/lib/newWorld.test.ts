import { expect, it } from "vitest";

import { fieldOf, settingsOf } from "./newWorld";

const fields = { "player-idle-timeout:on": { value: "false" }, "player-idle-timeout": { value: "30" }, "gameplay:pvp": { value: "true" } };

it("writes changed values by their key and the off value of a switch that stays off", () => {
  expect(settingsOf(fields, { "gameplay:pvp": "false", "player-idle-timeout": "10", version: "1.21.4" })).toEqual({ pvp: "false", "player-idle-timeout": "0" });
  expect(settingsOf(fields, { "player-idle-timeout:on": "true", "player-idle-timeout": "10" })).toEqual({ "player-idle-timeout": "10" });
});

it("finds the field of an error key", () => {
  expect(fieldOf(fields, "pvp")).toBe("gameplay:pvp");
  expect(fieldOf(fields, "nope")).toBeUndefined();
});
