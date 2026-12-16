import { Toggle } from "@base-ui/react/toggle";
import { ToggleGroup } from "@base-ui/react/toggle-group";
import { useId, useState } from "react";

import { Switch } from "@/components/ui/switch";
import { TimeBar } from "@/components/ui/time-bar";
import { cn } from "@/lib/cn";
import type { Field } from "@/lib/settingsForm";
import { crossesMidnight, DAYS, formatWindow, overlaps, parseWindow, takenPieces, type TimeWindow } from "@/lib/timeWindow";
import { SettingRow } from "./SettingRow";

// a time window of the schedule: switch, bar with both ends, exact times, the days it starts on; off keeps the last window greyed out
export function WindowField({ field, value, locked, unsaved, other, error, onChange }: { field: Field; other?: string; error?: string; value: string; locked: string | null; unsaved?: boolean; onChange: (v: string) => void }) {
  const id = useId();
  const now = parseWindow(value);
  const [last, setLast] = useState(() => parseWindow(field.value) ?? parseWindow(field.window!)!);
  const shown = now ?? last;
  const disabled = !now || !!locked;
  const rival = other ? parseWindow(other) : null;
  const taken = rival ? takenPieces(shown, rival) : [];
  const put = (next: Partial<TimeWindow>) => {
    const w = { ...shown, ...next };
    if (!w.from || !w.to || w.from === w.to || w.days.length === 0) return;
    // forced on wins over forced off: the edge stops at the other window
    if (rival && overlaps(w, rival)) return;
    setLast(w);
    onChange(formatWindow(w));
  };
  const time = (edge: "from" | "to", name: string) => (
    <label className="flex items-center gap-2">
      <span className="w-9">{name}</span>
      <input type="time" required value={shown[edge]} disabled={disabled} onChange={(e) => put({ [edge]: e.target.value })} className="edge h-11 bg-ground px-2 font-mono text-base text-(--value) tabular-nums disabled:cursor-not-allowed" />
    </label>
  );
  const below = (
    <div className={cn(disabled && "opacity-50", !now && "[--on:var(--color-muted)]")}>
      <TimeBar label={field.label} from={shown.from} to={shown.to} disabled={disabled} taken={taken} allowed={(from, to) => !rival || !overlaps({ ...shown, from, to }, rival)} onChange={(from, to) => put({ from, to })} />
      {taken.length > 0 && !disabled && <p className="mt-1 text-xs text-muted">Grey is taken by the {field.id === "forced-on" ? "forced off" : "forced on"} window. Forced on wins, so they cannot overlap.</p>}
      <div className="mt-3 flex flex-wrap items-center justify-between gap-x-6 gap-y-3 text-sm">
        <div className="flex flex-wrap items-center gap-x-4 gap-y-2">
          {time("from", "From")}
          {time("to", "To")}
          {crossesMidnight(shown.from, shown.to) && <span className="text-xs text-muted">next day</span>}
        </div>
        <ToggleGroup multiple value={shown.days} onValueChange={(days) => put({ days })} disabled={disabled} aria-label={field.label + ": days it starts"} className="grid w-full grid-cols-7 gap-1 sm:w-auto">
          {DAYS.map((d) => (
            <Toggle key={d} value={d} className="edge h-11 min-w-0 cursor-pointer bg-raised text-xs font-bold capitalize select-none hover:bg-line data-disabled:cursor-not-allowed data-pressed:edge-pressed data-pressed:bg-(--on) data-pressed:text-on-solid sm:w-12">
              {d}
            </Toggle>
          ))}
        </ToggleGroup>
      </div>
    </div>
  );
  return (
    <SettingRow id={field.id} label={field.label} controlId={id} info={field.note} fit="inline" unsaved={unsaved} error={error} waiting={field.waiting} live={field.live} lock={locked ?? undefined} below={below}>
      <Switch id={id} label={field.label} checked={!!now} disabled={!!locked} onChange={(on) => onChange(on ? formatWindow(last) : "")} />
    </SettingRow>
  );
}
