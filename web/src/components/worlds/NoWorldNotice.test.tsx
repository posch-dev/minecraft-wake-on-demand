// @vitest-environment happy-dom
import { act } from "react";
import { createRoot } from "react-dom/client";
import { expect, it, vi } from "vitest";

import { NoWorldNotice } from "./NoWorldNotice";
import { useNoWorld } from "./useNoWorld";

let status: { no_world?: boolean } | undefined;
vi.mock("@/lib/live", () => ({ useDashboard: () => ({ view: status && { status }, live: true }) }));

function Probe() {
  return useNoWorld() ? <NoWorldNotice /> : null;
}
const text = () => {
  const root = createRoot(document.body.appendChild(document.createElement("div")));
  act(() => root.render(<Probe />));
  const t = document.body.textContent;
  const href = document.querySelector("a")?.getAttribute("href");
  act(() => root.unmount());
  document.body.replaceChildren();
  return [t, href];
};

it("shows only when the server says there is no world, with the link to New world", () => {
  vi.stubGlobal("IS_REACT_ACT_ENVIRONMENT", true);
  status = undefined;
  expect(text()[0]).toBe("");
  status = {};
  expect(text()[0]).toBe("");
  status = { no_world: true };
  expect(text()).toEqual(["No world yet. Create one to use the server.", "#/world?new"]);
});
