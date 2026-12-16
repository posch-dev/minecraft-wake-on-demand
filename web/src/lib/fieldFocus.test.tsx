// @vitest-environment happy-dom
import { useEffect, useRef, useState } from "react";
import { act } from "react";
import { createRoot } from "react-dom/client";
import { expect, it } from "vitest";

import { Dropdown } from "@/components/ui/dropdown";
import { InfoIcon } from "@/components/ui/info";
import { NumberSlider } from "@/components/ui/number-slider";
import { SwitchField } from "@/components/ui/switch-field";
import { useFieldFocus } from "./fieldFocus";

(globalThis as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT = true;

function Row({ id, swap, children }: { id: string; swap?: boolean; children?: React.ReactNode }) {
  const ref = useRef<HTMLDivElement>(null);
  useFieldFocus(id, ref);
  return (
    <div ref={ref} data-control>
      {swap === undefined ? children : swap ? <select id={id} /> : <input id={id} />}
    </div>
  );
}

async function jump(field: string, ui: React.ReactNode) {
  location.hash = "#/x?field=" + field;
  const box = document.body.appendChild(document.createElement("div"));
  const root = createRoot(box);
  await act(async () => root.render(ui));
  await act(async () => void (await new Promise((r) => setTimeout(r, 50))));
  const active = document.activeElement;
  await act(async () => root.unmount());
  return active;
}

it("focuses the switch, not the info button before it", async () => {
  const el = await jump("white-list", <Row id="white-list"><SwitchField label="Whitelist on" info="x" checked={false} onChange={() => {}} /></Row>);
  expect(el?.getAttribute("role")).toBe("switch");
});

it.each([3, 12])("focuses a dropdown of %i items, not the info icon before it", async (n) => {
  const items = Array.from({ length: n }, (_, i) => ({ value: "v" + i, label: "v" + i }));
  const el = await jump("type", <Row id="type"><InfoIcon about="Type" text="x" /><Dropdown id="type" label="Type" items={items} value="v0" onChange={() => {}} /></Row>);
  expect(el?.getAttribute("role")).toBe("combobox");
});

it("focuses a number field, not the slider's wrapper", async () => {
  const el = await jump("slots", <Row id="slots"><NumberSlider id="slots" label="Slots" value={10} min={1} max={100} onChange={() => {}} /></Row>);
  expect(["INPUT", "BUTTON"]).toContain(el?.tagName);
});

it("keeps the focus when the control is swapped after the jump", async () => {
  function Swap() {
    const [on, set] = useState(false);
    useEffect(() => {
      const id = setTimeout(() => set(true), 10);
      return () => clearTimeout(id);
    }, []);
    return <Row id="version" swap={on} />;
  }
  const el = await jump("version", <Swap />);
  expect(el?.tagName).toBe("SELECT");
});
