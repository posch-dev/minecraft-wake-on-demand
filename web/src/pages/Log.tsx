import { ListFilter } from "lucide-react";
import { Fragment, useDeferredValue, useEffect, useState } from "react";

import { ChoiceRow } from "@/components/log/ChoiceRow";
import { Hits } from "@/components/log/Hits";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { DownloadMenu } from "@/components/ui/download-menu";
import { FollowScroll } from "@/components/ui/follow-scroll";
import { TextField } from "@/components/ui/text-field";
import { cn } from "@/lib/cn";
import { clockSeconds, dayLabel, full } from "@/lib/format";
import { logFilters, logLevels, logSources, useLog, type LogLevel } from "@/lib/log";
import { defaultView, logMatches, logRanges, readView, viewHash, viewQuery, type LogView } from "@/lib/logView";
import { useNow } from "@/lib/useNow";

// bar + colour per level, screen readers get the word
const levelLook: Record<LogLevel, string> = {
  debug: "border-transparent text-muted",
  info: "border-transparent",
  warning: "border-amber text-amber",
  error: "border-blood font-bold text-blood",
};

const sourceTitles = { cli: "mcwod commands", web: "This web page", auto: "McWOD itself: joins, schedule, timers" };
const rangeTitles = { any: "All of the history", "1h": "Last hour", "24h": "Last 24 hours", "7d": "Last 7 days", custom: "Pick from and to" };

// McWOD events live: filter by kind, level, source and time, full-text search with the hits marked; the view sits in the link (#/log?...)
export function Log() {
  const { lines } = useLog();
  const [view, setView] = useState<LogView>(() => readView(location.hash));
  const [open, setOpen] = useState(false);
  const now = useNow();
  const active = (["level", "source", "range"] as const).filter((k) => view[k] !== defaultView[k]).length;
  const set = (patch: Partial<LogView>) => setView((v) => ({ ...v, ...patch }));
  useEffect(() => history.replaceState(null, "", viewHash(view)), [view]);
  const search = useDeferredValue(view.search);
  const shown = (lines ?? []).filter((l) => logMatches(l, { ...view, search }, now));

  return (
    <div className="mx-auto flex h-full min-h-72 flex-col gap-3 [[data-short]_&]:min-h-0">
      <div className="flex flex-col gap-2">
        <div className="flex gap-2">
          <div className="min-w-0 flex-1">
            <TextField label="Search" hideLabel type="search" placeholder="Search text or player" value={view.search} onChange={(e) => set({ search: e.target.value })} />
          </div>
          <DownloadMenu
            choices={[
              { label: "Current view", detail: `The ${shown.length} lines shown now, with search and filters.`, method: "GET", path: (s) => `/log/export?${viewQuery(view, now)}&settings=${s ? "1" : "0"}` },
              { label: "Everything", detail: "All McWOD events, no filter.", method: "GET", path: (s) => `/log/export?scope=all&settings=${s ? "1" : "0"}` },
            ]}
          />
        </div>
        <div className="[[data-kb]_&]:hidden [[data-short]_&]:hidden">
          <ChoiceRow label="kind" values={logFilters} value={view.filter as (typeof logFilters)[number]} onPick={(filter) => set({ filter })} />
        </div>
        <div className="[[data-kb]_&]:hidden [[data-short]_&]:hidden">
          <Button kind="ghost" aria-expanded={open} className="h-9 px-2" onClick={() => setOpen((o) => !o)}>
            <ListFilter className="size-4" /> More filters{active > 0 && <span className="tabular-nums"> ({active})</span>}
          </Button>
        </div>
        {open && (
          <div className="flex flex-col gap-2 [[data-kb]_&]:hidden [[data-short]_&]:hidden">
            <ChoiceRow label="level" values={logLevels} value={view.level} titles={{ debug: "debug and above", info: "info and above", warning: "warning and above", error: "errors only" }} onPick={(level) => set({ level })} />
            <ChoiceRow label="source" values={logSources} value={view.source as (typeof logSources)[number]} titles={sourceTitles} onPick={(source) => set({ source })} />
            <ChoiceRow label="time" values={logRanges} value={view.range} titles={rangeTitles} onPick={(range) => set({ range })} />
            {view.range === "custom" && (
              <div className="grid gap-3 sm:grid-cols-2">
                <TextField label="From" type="datetime-local" value={view.from} max={view.to || undefined} onChange={(e) => set({ from: e.target.value })} />
                <TextField label="To" type="datetime-local" value={view.to} min={view.from || undefined} onChange={(e) => set({ to: e.target.value })} />
              </div>
            )}
          </div>
        )}
      </div>
      <Card className="flex min-h-0 flex-1 flex-col p-0 sm:p-0">
        {lines === null ? (
          <p className="p-4 text-sm text-muted">Loading...</p>
        ) : shown.length === 0 ? (
          <p className="p-4 text-sm text-muted">{lines.length === 0 ? "Nothing yet" : "No match"}</p>
        ) : (
          <FollowScroll count={shown.length} className="min-h-0 flex-1">
            <ul className="p-2">
              {shown.map((l, i) => (
                <Fragment key={l.time + i}>
                  {(i === 0 || dayLabel(shown[i - 1].time) !== dayLabel(l.time)) && <li className="heading-pixel px-2 pt-3 pb-1 text-[0.6rem] text-muted">{dayLabel(l.time)}</li>}
                  <li title={`${l.level} · ${full(l.time)}`} className={cn("flex gap-2 border-l-[3px] px-2 py-1 hover:bg-line sm:gap-3", levelLook[l.level])}>
                    <span className="shrink-0 text-xs leading-6 text-muted tabular-nums">{clockSeconds(l.time)}</span>
                    <span aria-hidden className="w-4 shrink-0 text-center leading-6">{l.symbol}</span>
                    <span className="min-w-0 flex-1 text-sm leading-6 [overflow-wrap:anywhere]">
                      {l.level !== "info" && <span className="sr-only">{l.level}: </span>}
                      <Hits text={l.text} search={search} />
                    </span>
                  </li>
                </Fragment>
              ))}
            </ul>
          </FollowScroll>
        )}
      </Card>
      <p className="text-xs text-muted tabular-nums">
        {shown.length} / {lines?.length ?? 0}
      </p>
    </div>
  );
}
