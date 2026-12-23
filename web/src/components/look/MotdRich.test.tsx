// @vitest-environment happy-dom
import { act } from "react";
import { createRoot } from "react-dom/client";
import { expect, it, vi } from "vitest";

import MotdRich from "./MotdRich";

it("gives a new variable the colour of the text it lands in and marks that colour", async () => {
  vi.stubGlobal("IS_REACT_ACT_ENVIRONMENT", true);
  const root = createRoot(document.body.appendChild(document.createElement("div")));
  const onChange = vi.fn();
  const show = (insert: { name: string; n: number } | null) => act(async () => root.render(<MotdRich value="§cred" insert={insert} onChange={onChange} />));
  await show(null);
  await act(async () => {
    const text = document.querySelector(".ProseMirror p span")!.firstChild!;
    document.getSelection()!.setBaseAndExtent(text, 3, text, 3);
    document.dispatchEvent(new Event("selectionchange"));
  });
  await show({ name: "players", n: 1 });
  expect(onChange).toHaveBeenLastCalledWith(expect.stringMatching(/§c\{players\}/));
  expect(document.querySelector('[aria-label="Colour #ff5555"]')!.getAttribute("aria-pressed")).toBe("true");
  act(() => root.unmount());
  document.body.replaceChildren();
});
