import { expect, it } from "vitest";

import { validName } from "@/lib/worldName";

it("takes what the server takes", () => {
  expect(["world2", "Bau-welt_1"].every(validName)).toBe(true);
  expect(["Bauwelt 2", "-x", "", "a".repeat(33)].some(validName)).toBe(false);
});
