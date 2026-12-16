import { expect, it } from "vitest";

import { wakeAction } from "./players";

it("wake switch gives the default action when it matches the default", () => {
  expect(wakeAction(true, false)).toBe("wake-default");
  expect(wakeAction(false, false)).toBe("wake-no");
  expect(wakeAction(true, true)).toBe("wake-yes");
  expect(wakeAction(false, true)).toBe("wake-default");
});
