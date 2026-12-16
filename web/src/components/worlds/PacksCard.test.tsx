// @vitest-environment happy-dom
import { act } from "react";
import { createRoot } from "react-dom/client";
import { expect, it, vi } from "vitest";

import type { World } from "@/lib/worlds";

import { PacksCard } from "./PacksCard";

const pack = (name: string, enabled?: boolean) => ({ name, enabled, size_bytes: 1, builtin: false, pending: false });
vi.mock("@/lib/api", () => ({ onUnauthorized: () => {}, api: { get: async (p: string) => (!p.startsWith("/worlds/packs?") ? [] : { packs: [pack("on.zip", true), pack("off.zip", false), pack("unknown.zip")], updates: [], notes: {} }) } }));
vi.mock("@/lib/live", () => ({ useDashboard: () => ({ view: undefined, live: true }), offlineReason: () => undefined }));

it("does not show a pack of unknown state as on", async () => {
  vi.stubGlobal("IS_REACT_ACT_ENVIRONMENT", true);
  const root = createRoot(document.body.appendChild(document.createElement("div")));
  await act(async () => root.render(<PacksCard world={{ name: "Notchland" } as World} locks={{}} refreshKey="" />));
  await act(async () => void (await new Promise((r) => setTimeout(r, 50))));
  expect([...document.querySelectorAll("[role=switch]")].map((s) => s.getAttribute("aria-checked"))).toEqual(["true", "false", "false"]);
  act(() => root.unmount());
});
