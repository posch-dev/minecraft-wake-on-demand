// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";

import { UpdateCard } from "./UpdateCard";

const dash = vi.hoisted(() => ({ view: null as unknown, live: true }));
vi.mock("@/lib/live", () => ({ useDashboard: () => dash, offlineReason: () => undefined }));

let host: HTMLDivElement;
let root: Root;
beforeEach(() => {
  (globalThis as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT = true;
  host = document.createElement("div");
  document.body.append(host);
  root = createRoot(host);
});
afterEach(() => {
  act(() => root.unmount());
  host.remove();
});

const show = (status: object, locked: Record<string, string> = {}) => {
  dash.view = { status, locked };
  act(() => root.render(<UpdateCard />));
};
const button = () => [...host.querySelectorAll("button")].find((b) => b.textContent?.includes("Update now")) as HTMLButtonElement;

it("shows the newer version with the changes and a working button", () => {
  show({ mcwod_version: "1.2.0", update_version: "1.3.0", update_url: "https://example.test/r" });
  expect(host.textContent).toContain("McWOD v1.2.0");
  expect(host.textContent).toContain("Version v1.3.0 is available");
  expect(host.querySelector("a")?.getAttribute("href")).toBe("https://example.test/r");
  expect(button().disabled).toBe(false);
});

it("says a major version is never installed by itself", () => {
  show({ mcwod_version: "1.2.0", update_version: "2.0.0", update_major: true });
  expect(host.textContent).toContain("never installed by itself");
});

it("greys the button when there is nothing to install and shows the last result", () => {
  show({ mcwod_version: "1.2.0", update_result: "Update to 1.3.0 rolled back", update_failed: true }, { "update-now": "no update available" });
  expect(host.textContent).toContain("McWOD is up to date.");
  expect(host.textContent).toContain("Last update: Update to 1.3.0 rolled back");
  expect(button().disabled).toBe(true);
});
