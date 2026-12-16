import { expect, it } from "vitest";

import { splitChange } from "./changes";

it("takes a change apart", () => {
  expect(splitChange("Slots: 10 -> 20")).toEqual({ label: "Slots", from: "10", to: "20", note: undefined });
  expect(splitChange("Resource pack URL:  -> http://example.com/a.zip")).toMatchObject({ from: "", to: "http://example.com/a.zip" });
  expect(splitChange("Resource pack URL: http://example.com/a.zip -> ")).toMatchObject({ from: "http://example.com/a.zip", to: "" });
  expect(splitChange("Difficulty: Normal -> Easy\nSurvival keeps Hard")).toMatchObject({ to: "Easy", note: "Survival keeps Hard" });
});

it("leaves other lines whole", () => {
  expect(splitChange("added discord")).toEqual({ label: "added discord" });
});
