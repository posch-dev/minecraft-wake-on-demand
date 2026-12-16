// @vitest-environment happy-dom
import { act } from "react";
import { createRoot } from "react-dom/client";
import { expect, it, vi } from "vitest";

import { ListPreview } from "./ListPreview";

it("dropping an image on the icon of a state hands it over with that state", async () => {
  const drop = vi.fn();
  const box = document.body.appendChild(document.createElement("div"));
  const preview = { base: "default" as const, version: "1", asleep: [], waking: [], online: [], own_asleep: false, own_waking: false };
  await act(async () => createRoot(box).render(<ListPreview preview={preview} values={{}} edit={{ icon: vi.fn(), motd: vi.fn(), drop, staged: {} }} />));
  const file = new File(["x"], "a.png", { type: "image/png" });
  const img = box.querySelector('img[alt="Icon while waking"]')!;
  await act(async () => {
    const e = new Event("drop", { bubbles: true, cancelable: true });
    Object.assign(e, { dataTransfer: { files: [file], items: [{ kind: "file", type: file.type, getAsFile: () => file }], types: ["Files"] } });
    img.dispatchEvent(e);
    await new Promise((r) => setTimeout(r, 20));
  });
  expect(drop).toHaveBeenCalledWith("waking", file);
});

it("an own asleep picture shows although there is no base icon", async () => {
  const box = document.body.appendChild(document.createElement("div"));
  const preview = { base: "none" as const, version: "1", asleep: [], waking: [], online: [], own_asleep: true, own_waking: false };
  await act(async () => createRoot(box).render(<ListPreview preview={preview} values={{}} />));
  expect(box.querySelector('img[alt="Icon while asleep"]')).not.toBeNull();
  expect(box.querySelector('img[alt="Icon while online"]')).toBeNull();
});
