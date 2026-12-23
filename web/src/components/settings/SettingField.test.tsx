// @vitest-environment happy-dom
import { act } from "react";
import { createRoot } from "react-dom/client";
import { expect, it, vi } from "vitest";

import type { Field } from "@/lib/settingsForm";
import { SettingField } from "./SettingField";

const field = { id: "port", label: "Port", value: "25565", group: "g", kind: "number", restart: false, min: 1, max: 65535 } satisfies Field;

async function mount(error?: string) {
  vi.stubGlobal("IS_REACT_ACT_ENVIRONMENT", true);
  const root = createRoot(document.body.appendChild(document.createElement("div")));
  act(() => root.render(<SettingField field={field} value="25565" locked={null} error={error} onChange={() => {}} />));
  const input = document.querySelector<HTMLInputElement>('input[aria-label="Port"]')!;
  act(() => {
    Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, "value")!.set!.call(input, "70000");
    input.dispatchEvent(new Event("input", { bubbles: true }));
  });
  const text = document.body.textContent;
  act(() => root.unmount());
  document.body.replaceChildren();
  return text;
}

it("says the highest value for a typed number without slider", async () => {
  expect(await mount()).toContain("Highest is 65535.");
});

it("shows the fixed end of a DuckDNS name", () => {
  vi.stubGlobal("IS_REACT_ACT_ENVIRONMENT", true);
  const root = createRoot(document.body.appendChild(document.createElement("div")));
  act(() => root.render(<SettingField field={{ id: "duck-domain", label: "Subdomain", value: "example", group: "domain", kind: "text", restart: true }} value="example" locked={null} onChange={() => {}} />));
  expect(document.body.textContent).toContain(".duckdns.org");
  act(() => root.unmount());
  document.body.replaceChildren();
});

it("shows no range hint next to an own error", async () => {
  expect(await mount("Port is taken")).not.toContain("Highest is");
});
