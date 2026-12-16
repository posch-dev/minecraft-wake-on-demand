import { expect, it } from "vitest";

import { folderName, shownName, validName } from "./worldName";

it("a world name has no spaces, it only shows them", () => {
  expect(validName("My World")).toBe(false);
  expect(folderName("My World")).toBe("My_World");
  expect(validName(folderName("My World"))).toBe(true);
  expect(shownName("My_World")).toBe("My World");
  expect(folderName(shownName("My_World"))).toBe("My_World");
});
