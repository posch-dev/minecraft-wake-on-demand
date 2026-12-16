// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";

import { NewWorldDialog } from "./NewWorldDialog";

let root: Root;
const note = "Minecraft 1.20.4 only has these settings here, more in server.properties.";
beforeEach(() => {
  vi.stubGlobal("IS_REACT_ACT_ENVIRONMENT", true);
  vi.stubGlobal("EventSource", class { addEventListener() {} close() {} });
  vi.stubGlobal("fetch", async (path: string) => new Response(JSON.stringify(path.includes("items") ? { items: [], suggest: null } : path.includes("new-fields") ? { ready: true, note, world: "", running: false, groups: [], fields: [] } : {})));
  root = createRoot(document.body.appendChild(document.createElement("div")));
});
afterEach(() => {
  act(() => root.unmount());
  document.body.replaceChildren();
  vi.unstubAllGlobals();
});

it("says why the settings are few and shows no empty More settings", async () => {
  act(() => root.render(<NewWorldDialog open worlds={[]} onClose={() => {}} onDone={() => {}} />));
  await act(() => new Promise((r) => setTimeout(r, 600)));
  expect(document.body.textContent).toContain(note);
  expect(document.body.textContent).not.toContain("More settings");
});
