// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";

import { App } from "./App";
import { setLeaveGuard } from "./lib/leaveGuard";

vi.mock("@/lib/auth", () => ({ loadAuth: async () => {}, useAuth: () => ({ logged_in: true }) }));
vi.mock("@/layout/AppShell", () => ({ AppShell: ({ page, inviting }: { page: string; inviting: boolean }) => page + (inviting ? " + invite" : "") }));

let root: Root;
const show = () => act(async () => root.render(<App />));
const go = (hash: string) =>
  act(async () => {
    location.hash = hash;
    await new Promise((r) => setTimeout(r, 20));
  });

beforeEach(() => {
  vi.stubGlobal("IS_REACT_ACT_ENVIRONMENT", true);
  root = createRoot(document.body.appendChild(document.createElement("div")));
});

afterEach(() => {
  act(() => root.unmount());
  document.body.replaceChildren();
  setLeaveGuard(null);
  vi.unstubAllGlobals();
});

it("opens #/invite over the page and asks nothing about unsaved work", async () => {
  location.hash = "#/server";
  await show();
  const guard = vi.fn();
  setLeaveGuard(guard);
  await go("#/invite");
  expect(document.body.textContent).toBe("server + invite");
  expect(location.hash).toBe("#/server");
  expect(guard).not.toHaveBeenCalled();
});

it("starts on the dashboard when #/invite is the first link", async () => {
  location.hash = "#/invite";
  await show();
  expect(document.body.textContent).toBe("dashboard + invite");
  expect(location.hash).toBe("#/dashboard");
});
