// @vitest-environment happy-dom
import { act } from "react";
import { createRoot } from "react-dom/client";
import { expect, it, vi } from "vitest";

import type { LookState } from "@/lib/look";
import { IconPopup } from "./IconPopup";

(globalThis as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT = true;

async function dropOn(state: LookState) {
  const onSource = vi.fn();
  const box = document.body.appendChild(document.createElement("div"));
  const root = createRoot(box);
  await act(async () => root.render(<IconPopup state={state} values={{ "icon-source": "default" }} preview={null} staged={{}} onSource={onSource} onPut={vi.fn()} onClose={vi.fn()} />));
  const file = new File(["x"], "a.png", { type: "image/png" });
  const target = document.querySelector('[role="radiogroup"]')!;
  await act(async () => {
    const e = new Event("drop", { bubbles: true, cancelable: true });
    Object.assign(e, { dataTransfer: { files: [file], items: [{ kind: "file", type: file.type, getAsFile: () => file }], types: ["Files"] } });
    target.dispatchEvent(e);
    await new Promise((r) => setTimeout(r, 20));
  });
  await act(async () => root.unmount());
  return onSource;
}

it("a picture of its own for asleep or starting leaves the shared source alone", async () => {
  expect(await dropOn("waking")).not.toHaveBeenCalled();
  expect(await dropOn("asleep")).not.toHaveBeenCalled();
});

it("a picture for the online icon switches the source to custom", async () => {
  expect(await dropOn("online")).toHaveBeenCalledWith("custom");
});

it("a saved picture of its own shows as chosen, a staged delete takes it back", async () => {
  const preview = { base: "default" as const, version: "1", asleep: [], waking: [], online: [], own_asleep: true, own_waking: false };
  const checked = async (staged: object) => {
    const box = document.body.appendChild(document.createElement("div"));
    const root = createRoot(box);
    await act(async () => root.render(<IconPopup state="asleep" values={{ "icon-source": "default" }} preview={preview} staged={staged} onSource={vi.fn()} onPut={vi.fn()} onClose={vi.fn()} />));
    const on = [...document.querySelectorAll('[role="radio"]')].map((r) => r.getAttribute("aria-checked"));
    await act(async () => root.unmount());
    box.remove();
    return on;
  };
  expect(await checked({})).toEqual(["false", "false", "true"]);
  expect(await checked({ asleep: null })).toEqual(["true", "false", "false"]);
});
