import { useCallback, useEffect, useRef, useState } from "react";

import { SwitchField } from "@/components/ui/switch-field";
import { api } from "@/lib/api";
import { cn } from "@/lib/cn";
import { useFieldFocus } from "@/lib/fieldFocus";
import type { SettingsPage } from "@/lib/settingsForm";

const INFO: Record<string, string> = {
  "white-list": "Only players on the whitelist can join.",
  "enforce-whitelist": "Players you take off the whitelist are kicked at once.",
};

function Row({ id, label, checked, disabled, onChange }: { id: string; label: string; checked: boolean; disabled?: string; onChange: (on: boolean) => void }) {
  const ref = useRef<HTMLDivElement>(null);
  const hit = useFieldFocus(id, ref);
  return (
    <div ref={ref} data-control className={cn(hit && "outline-3 outline-sky", disabled && "opacity-60")}>
      <SwitchField label={label} info={INFO[id]} checked={checked} onChange={(on) => !disabled && onChange(on)} />
      {disabled && <p className="text-xs text-muted">{disabled}</p>}
    </div>
  );
}

export function WhitelistSwitches({ reloadKey }: { reloadKey: unknown }) {
  const [values, setValues] = useState<Record<string, string> | null>(null);
  const [failed, setFailed] = useState<string | null>(null);
  const load = useCallback(
    () =>
      api.get<SettingsPage>("/server").then(
        (p) => setValues(p.ready ? Object.fromEntries(p.fields.map((f) => [f.id, f.value])) : null),
        () => setValues(null),
      ),
    [],
  );
  useEffect(() => {
    void load();
  }, [load, reloadKey]);
  if (!values || values["white-list"] === undefined) return null;
  const set = async (id: string, on: boolean) => {
    try {
      await api.post("/server/save", { values: { [id]: String(on) }, loaded: { [id]: values[id] }, restart: false });
      setFailed(null);
    } catch (e) {
      setFailed(e instanceof Error && e.message ? e.message : "Could not save.");
    }
    await load();
  };
  const on = values["white-list"] === "true";
  return (
    <div className="mb-3 flex flex-col">
      <Row id="white-list" label="Whitelist on" checked={on} onChange={(v) => void set("white-list", v)} />
      {values["enforce-whitelist"] !== undefined && <Row id="enforce-whitelist" label="Enforce whitelist" checked={values["enforce-whitelist"] === "true"} disabled={on ? undefined : "Turn the whitelist on first."} onChange={(v) => void set("enforce-whitelist", v)} />}
      {failed && <p role="alert" className="whitespace-pre-line break-words text-sm font-bold text-blood">{failed}</p>}
    </div>
  );
}
