import { expect, it } from "vitest";

import { iconUrl } from "./look";

it("leaves out what is not edited, so the saved green dot counts", () => {
  expect(iconUrl("online", {}, "1")).toBe("/api/look/icon/online?v=1");
  expect(iconUrl("online", { "badge-dot": "false" }, "1")).toBe("/api/look/icon/online?v=1&badge-dot=false");
});
