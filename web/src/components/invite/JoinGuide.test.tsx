// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";

import { JoinGuide } from "./JoinGuide";

let root: Root;
const text = (p: { inside?: string; outside?: string }) => {
  act(() => root.render(<JoinGuide {...p} />));
  return document.body.textContent ?? "";
};

beforeEach(() => {
  vi.stubGlobal("IS_REACT_ACT_ENVIRONMENT", true);
  root = createRoot(document.body.appendChild(document.createElement("div")));
});

afterEach(() => {
  act(() => root.unmount());
  document.body.innerHTML = "";
});

it("types the outside address and names the inside one", () => {
  const t = text({ inside: "192.168.1.50", outside: "gronkh.duckdns.org" });
  expect(t).toContain("Type gronkh.duckdns.org as Server Address");
  expect(t).toContain("In the same network: 192.168.1.50");
});

it("says who a lone inside address is for", () => {
  const t = text({ inside: "192.168.1.50" });
  expect(t).toContain("Type 192.168.1.50 as Server Address");
  expect(t).toContain("only works inside your network");
});
