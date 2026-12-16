// @vitest-environment happy-dom
import { act } from "react";
import { createRoot } from "react-dom/client";
import { expect, it, vi } from "vitest";

import { ModrinthDialog } from "./ModrinthDialog";

const get = vi.fn(async (path: string) => (path.includes("addon-plan") ? ["fabric-api 0.9", "veinminer 2.0"] : [{ slug: "veinminer", name: "VeinMiner", downloads: 5, summary: "", author: "Notch", icon_url: "" }]));
const post = vi.fn<(path: string, body: unknown) => Promise<object>>(async () => ({}));
vi.mock("@/lib/api", () => ({ onUnauthorized: () => {}, api: { get: (p: string) => get(p), post: (p: string, b: unknown) => post(p, b) } }));

vi.mock("@/lib/live", () => ({ useDashboard: () => ({ view: undefined, live: true }), offlineReason: () => undefined }));

const settle = () => act(async () => void (await new Promise((r) => setTimeout(r, 400))));

it("names what a plugin brings before it is added, and adds only after the yes", async () => {
  vi.stubGlobal("IS_REACT_ACT_ENVIRONMENT", true);
  vi.stubGlobal("IntersectionObserver", class { observe() {} disconnect() {} });
  const root = createRoot(document.body.appendChild(document.createElement("div")));
  await act(async () => root.render(<ModrinthDialog open onClose={() => {}} world="Notchland" addon packs={[]} updates={[]} locks={{}} onChanged={() => {}} />));
  await settle();
  const button = (name: string) => [...document.querySelectorAll("button")].filter((b) => b.textContent?.trim() === name).at(-1) as HTMLButtonElement;
  await act(async () => button("Add").click());
  await settle();
  expect(post).not.toHaveBeenCalled();
  expect(document.body.textContent).toContain("Installs also: fabric-api 0.9");
  await act(async () => button("Add").click());
  await settle();
  expect(post).toHaveBeenCalledWith("/worlds/addons/add", { world: "Notchland", slug: "veinminer" });
  act(() => root.unmount());
});
