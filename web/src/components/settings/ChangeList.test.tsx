// @vitest-environment happy-dom
import { act } from "react";
import { createRoot } from "react-dom/client";
import { expect, it } from "vitest";

import { ChangeList } from "./ChangeList";

it("a MOTD change shows coloured lines, not codes", async () => {
  const box = document.body.appendChild(document.createElement("div"));
  await act(async () => createRoot(box).render(<ChangeList changes={["MOTD online: §aHi\\nthere -> plain"]} />));
  expect(box.textContent).not.toContain("§");
  expect(box.textContent).not.toContain("\\n");
  expect(box.querySelectorAll("span.block")).toHaveLength(2);
});
