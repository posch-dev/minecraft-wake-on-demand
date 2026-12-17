import { ArrowRight, Undo2 } from "lucide-react";
import { Fragment, useState } from "react";

import { ChoiceRow } from "@/components/log/ChoiceRow";
import { SaveDialog, type SaveAnswer } from "@/components/settings/SaveDialog";
import { ActionButton } from "@/components/ui/action-button";
import { Card } from "@/components/ui/card";
import { Hint } from "@/components/ui/hint";
import { api, ApiError } from "@/lib/api";
import { cn } from "@/lib/cn";
import { clock, dayLabel, full } from "@/lib/format";
import { useDashboard } from "@/lib/live";
import type { Check } from "@/lib/settingsForm";
import { areaNames, areas, revertLock, useSettingsHistory, valueText, type Area, type SettingChange } from "@/lib/settingsHistory";
import { shownName } from "@/lib/worldName";

const filters = ["all", ...areas.map((a) => areaNames[a])] as const;
const sourceNames = { cli: "Command line", web: "Web" };
const errorText = (e: unknown, fallback: string) => (e instanceof ApiError && e.message ? e.message : fallback);
const key = (c: SettingChange) => c.time + c.area + c.id;

interface Asking {
  change: SettingChange;
  check: Check;
}

// every saved setting change from cli and web, newest first, filter by area; Revert puts the old value back through the area's own save questions
export function History() {
  const { list, error, load } = useSettingsHistory();
  const { view } = useDashboard();
  const [filter, setFilter] = useState<(typeof filters)[number]>("all");
  const [asking, setAsking] = useState<Asking | null>(null);
  const [busy, setBusy] = useState<string | null>(null);
  const [notes, setNotes] = useState<Record<string, { ok: boolean; text: string }>>({});
  const note = (c: SettingChange, ok: boolean, text: string) => setNotes((n) => ({ ...n, [key(c)]: { ok, text } }));

  // the same restart question as the area's page
  const running: Record<Area, boolean> = { server: view?.layout === "Online", backups: view?.layout === "Online", mcwod: !!view && !view.locked["restart-mcwod"], look: false, webhooks: false };
  const values = (c: SettingChange) => ({ [c.id]: c.old ?? "" });

  const revert = async (c: SettingChange) => {
    setBusy(key(c));
    try {
      const check = await api.post<Check>(`/${c.area}/check`, { values: values(c), world: c.world });
      if (check.locks[c.id]) note(c, false, check.locks[c.id]);
      else if (check.changes.length === 0) note(c, true, "Already set to this.");
      else setAsking({ change: c, check });
    } catch (e) {
      note(c, false, errorText(e, "Could not check."));
    } finally {
      setBusy(null);
    }
  };

  const answer = async (a: SaveAnswer) => {
    const c = asking!.change;
    setAsking(null);
    if (a.kind !== "save") return;
    setBusy(key(c));
    try {
      await api.post(`/${c.area}/save`, { values: values(c), world: c.world, restart: a.restart });
      note(c, true, "Reverted.");
      await load();
    } catch (e) {
      note(c, false, errorText(e, "Could not save."));
    } finally {
      setBusy(null);
    }
  };

  const shown = (list ?? []).filter((c) => filter === "all" || areaNames[c.area] === filter);
  return (
    <div className="mx-auto flex max-w-5xl flex-col gap-3">
      <ChoiceRow label="area" values={filters} value={filter} onPick={setFilter} />
      <Card className="p-0 sm:p-0">
        {list === null ? (
          <p className="p-4 text-sm text-muted">{error ?? "Loading..."}</p>
        ) : shown.length === 0 ? (
          <p className="p-4 text-sm text-muted">{list.length === 0 ? "No saved changes yet" : "None in this area"}</p>
        ) : (
          <ul className="p-2">
            {shown.map((c, i) => (
              <Fragment key={key(c)}>
                {(i === 0 || dayLabel(shown[i - 1].time) !== dayLabel(c.time)) && <li className="heading-pixel px-2 pt-3 pb-1 text-[0.6rem] text-muted">{dayLabel(c.time)}</li>}
                <Row change={c} busy={busy === key(c)} note={notes[key(c)]} onRevert={() => void revert(c)} />
              </Fragment>
            ))}
          </ul>
        )}
      </Card>
      <p className="text-xs text-muted tabular-nums">
        {shown.length} / {list?.length ?? 0}
      </p>
      {asking && <SaveDialog check={asking.check} running={running[asking.change.area]} restartName={asking.change.area === "mcwod" ? "McWOD" : "server"} leaving={false} onAnswer={(a) => void answer(a)} />}
    </div>
  );
}

function Row({ change: c, busy, note, onRevert }: { change: SettingChange; busy: boolean; note?: { ok: boolean; text: string }; onRevert: () => void }) {
  const lock = revertLock(c);
  return (
    <li className="flex flex-col gap-2 px-2 py-2 hover:bg-line sm:flex-row sm:items-center sm:gap-4">
      <div className="min-w-0 flex-1">
        <p className="flex flex-wrap items-baseline gap-x-2 text-sm">
          <span className="font-bold [overflow-wrap:anywhere]">{c.label}</span>
          <span className="text-xs text-muted">{areaNames[c.area]}{c.world && ` · ${c.world === "*" ? "all worlds" : shownName(c.world)}`}</span>
        </p>
        {c.secret ? (
          <p className="text-sm text-muted italic">changed</p>
        ) : (
          <p className="flex flex-wrap items-center gap-x-2 font-mono text-sm [overflow-wrap:anywhere]">
            <span className="text-muted line-through">{valueText(c.old)}</span>
            <ArrowRight aria-label="to" className="size-3.5 shrink-0 text-muted" />
            <span>{valueText(c.new)}</span>
          </p>
        )}
        {note && (
          <p role="status" className={cn("mt-1 text-sm", note.ok ? "text-grass-hi" : "font-bold text-blood")}>
            {note.text}
          </p>
        )}
      </div>
      <div className="flex items-center justify-between gap-3 sm:justify-end">
        <Hint short={`${sourceNames[c.source] ?? c.source} · ${clock(c.time)}`} detail={full(c.time)} className="text-xs text-muted tabular-nums">
          {c.source} · {clock(c.time)}
        </Hint>
        <ActionButton hint={`Set back to ${valueText(c.old)}`} detail="Asks first, like Save on its page" locked={lock ?? undefined} busy={busy} onClick={onRevert}>
          <Undo2 className="size-4" /> Revert
        </ActionButton>
      </div>
    </li>
  );
}
