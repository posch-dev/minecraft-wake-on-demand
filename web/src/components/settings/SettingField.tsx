import { NumberField } from "@base-ui/react/number-field";
import { Radio } from "@base-ui/react/radio";
import { RadioGroup } from "@base-ui/react/radio-group";
import { Minus, Plus } from "lucide-react";
import { useId, useState } from "react";

import { MotdEditor } from "@/components/look/MotdEditor";
import { Button } from "@/components/ui/button";

import { ChoiceCards } from "@/components/ui/choice-cards";
import { Dropdown } from "@/components/ui/dropdown";
import { NumberSlider } from "@/components/ui/number-slider";
import { rangeHint } from "@/lib/rangeHint";
import { Suffix } from "@/components/ui/suffix";
import { Switch } from "@/components/ui/switch";
import { choiceIcons } from "@/lib/choiceIcons";
import { cn } from "@/lib/cn";
import { sentence } from "@/lib/format";
import type { Field } from "@/lib/settingsForm";
import { SettingRow } from "./SettingRow";
import { WindowField } from "./WindowField";

const SEGMENT_MAX = 4;
// a wider range is too coarse on a slider, it gets the plain field
const SLIDER_MAX = 200;
const box = "edge bg-ground text-(--value) focus-visible:outline-sky";

interface ControlProps {
  field: Field;
  id: string;
  value: string;
  disabled: boolean;
  invalid?: boolean;
  onChange: (v: string) => void;
}

function SegmentControl({ field, value, disabled, onChange }: ControlProps) {
  return (
    <RadioGroup value={value} onValueChange={(v) => onChange(String(v))} disabled={disabled} aria-label={field.label} className="flex flex-wrap gap-2">
      {field.options?.map((o) => (
        <Radio.Root key={o} value={o} className="edge flex h-11 min-w-11 cursor-pointer select-none items-center justify-center bg-raised px-4 text-sm font-bold hover:bg-line data-checked:bg-(--on) data-checked:text-on-solid data-disabled:cursor-not-allowed">
          {o}
        </Radio.Root>
      ))}
    </RadioGroup>
  );
}

function DropdownControl({ field, id, value, disabled, onChange }: ControlProps) {
  return <Dropdown id={id} label={field.label} items={(field.options ?? []).map((o) => ({ value: o, label: o }))} value={value} disabled={disabled} onChange={onChange} className="bg-ground text-(--value)" />;
}

function CardsControl({ field, value, disabled, onChange }: ControlProps) {
  return <ChoiceCards label={field.label} cards={field.options!.map((o) => ({ value: o, label: sentence(o), icon: choiceIcons[o] }))} value={value} disabled={disabled} onChange={onChange} />;
}

function NumberControl({ field, id, value, disabled, invalid, onChange }: ControlProps) {
  const step = "size-12 shrink-0 flex items-center justify-center bg-raised text-ink hover:bg-line data-disabled:cursor-not-allowed";
  const [typed, setTyped] = useState("");
  const hint = invalid || field.min === undefined || field.max === undefined ? undefined : rangeHint(typed, field.min, field.max);
  return (
    <div>
    <NumberField.Root value={value === "" ? null : Number(value)} onValueChange={(n) => onChange(n === null ? "" : String(n))} min={field.min} max={field.max} allowOutOfRange format={{ useGrouping: false }} disabled={disabled}>
      <NumberField.Group className="flex">
        <NumberField.Decrement className={cn(box, step)} aria-label={`Decrease ${field.label}`}>
          <Minus className="size-5" />
        </NumberField.Decrement>
        <NumberField.Input id={id} onInput={(e) => setTyped(e.currentTarget.value)} aria-label={field.label} aria-invalid={invalid} className={cn(box, invalid && "outline-2 outline-blood", "h-12 min-w-0 flex-1 px-2 text-center font-mono text-base tabular-nums")} />
        <NumberField.Increment className={cn(box, step)} aria-label={`Increase ${field.label}`}>
          <Plus className="size-5" />
        </NumberField.Increment>
      </NumberField.Group>
    </NumberField.Root>
    {hint && <p role="status" className="mt-1 text-xs font-bold text-amber">{hint}</p>}
    </div>
  );
}

function TextControl({ field, id, value, disabled, onChange }: ControlProps) {
  const [editing, setEditing] = useState(false);
  const suffix = field.id === "duck-domain" ? ".duckdns.org" : undefined;
  const input = <input id={id} type={field.secret ? "password" : "text"} autoComplete="off" aria-label={field.label} value={value} disabled={disabled} onChange={(e) => onChange(e.target.value)} className={cn(box, "h-12 w-full px-3 font-mono text-base placeholder:text-muted disabled:cursor-not-allowed", suffix && "pr-34")} />;
  if (!field.id.startsWith("motd-")) return <Suffix text={suffix}>{input}</Suffix>;
  return (
    <div className="flex gap-2">
      {input}
      <Button disabled={disabled} onClick={() => setEditing(true)}>Edit</Button>
      {editing && <MotdEditor open title={field.label} value={value} onClose={() => setEditing(false)} onApply={onChange} />}
    </div>
  );
}

function Control(p: ControlProps) {
  const f = p.field;
  if (f.kind === "check") return <Switch id={p.id} label={f.label} checked={p.value === "true"} disabled={p.disabled} onChange={(on) => p.onChange(String(on))} />;
  if (slides(f)) return <NumberSlider id={p.id} label={f.label} value={Number(p.value)} min={f.min!} max={f.max!} disabled={p.disabled} onChange={(n) => p.onChange(String(n))} />;
  if (f.kind === "number") return <NumberControl {...p} />;
  if (f.kind === "text") return <TextControl {...p} />;
  if (pictured(f)) return <CardsControl {...p} />;
  return segmented(f) ? <SegmentControl {...p} /> : <DropdownControl {...p} />;
}

const slides = (f: Field) => f.kind === "number" && f.min !== undefined && f.max !== undefined && f.max - f.min <= SLIDER_MAX;
const pictured = (f: Field) => f.kind === "choice" && !!f.options?.length && f.options.every((o) => o in choiceIcons);
const segmented = (f: Field) => f.kind === "choice" && !f.dropdown && (f.options?.length ?? 0) <= SEGMENT_MAX;
const onOff = (f: Field, value?: string) => (f.kind !== "check" || value === undefined ? value : value === "true" ? "On" : "Off");

export function SettingField({ field, other, value, locked, unsaved, warning, error, compact, onChange }: { field: Field; other?: string; compact?: boolean; value: string; locked: string | null; unsaved?: boolean; warning?: string; error?: string; onChange: (v: string) => void }) {
  const id = useId();
  if (field.window) return <WindowField field={field} other={other} error={error} value={value} locked={locked} unsaved={unsaved} onChange={onChange} />;
  return (
    <SettingRow id={field.id} label={field.label} controlId={segmented(field) ? undefined : id} info={field.note} nowrap={compact} fit={field.kind === "check" && !compact ? "inline" : field.kind === "number" && !slides(field) ? "number" : "wide"} unsaved={unsaved} waiting={field.waiting} live={onOff(field, field.live)} lock={locked ?? undefined} warning={warning} error={error}>
      <Control field={field} id={id} value={value} disabled={!!locked} invalid={!!error} onChange={onChange} />
    </SettingRow>
  );
}
