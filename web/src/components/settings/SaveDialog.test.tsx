// @vitest-environment happy-dom
import { act } from "react";
import { createRoot } from "react-dom/client";
import { describe, expect, it } from "vitest";

import type { Check } from "@/lib/settingsForm";

import { SaveDialog } from "./SaveDialog";

const check: Check = { changes: ["Difficulty: easy -> hard"], warnings: [], field_warnings: {}, locks: {}, errors: {}, restart: true };

function show(running: boolean) {
  const host = document.createElement("div");
  document.body.append(host);
  act(() => createRoot(host).render(<SaveDialog check={check} running={running} leaving={false} onAnswer={() => {}} />));
  return document.body.textContent ?? "";
}

describe("SaveDialog", () => {
  it("offers a restart only while the server runs", () => {
    expect(show(true)).toContain("Restart now");
    document.body.innerHTML = "";
    const asleep = show(false);
    expect(asleep).not.toContain("Restart now");
    expect(asleep).toContain("Applies at the next start");
  });
});
