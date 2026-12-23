import { ChevronDown, ChevronRight, Pencil, Plus } from "lucide-react";
import { useState } from "react";

import { ActionButton } from "@/components/ui/action-button";
import { Badge } from "@/components/ui/badge";
import { Card } from "@/components/ui/card";
import { Hint } from "@/components/ui/hint";
import { WorldIcon } from "@/components/world/WorldIcon";
import { bytes, full, whenText } from "@/lib/format";
import type { World, WorldDetail, WorldsView } from "@/lib/worlds";
import { shownName } from "@/lib/worldName";

// the worlds on the server: symbol (a tap changes it), name, size, age; Use and Delete in the row, New above; locked buttons say why
// what is special about a world, shown when its row is opened
function Details({ detail }: { detail?: WorldDetail }) {
  if (!detail) return null;
  const own = Object.keys(detail.own).length;
  return (
    <dl className="grid basis-full grid-cols-[auto_1fr] gap-x-4 gap-y-1 pb-1 pl-3 text-sm">
      <dt className="text-muted">Mode</dt>
      <dd>{detail.hardcore ? "Hardcore" : "Normal"}</dd>
      <dt className="text-muted">Own settings</dt>
      <dd>{own === 0 ? "none" : own}</dd>
      <dt className="text-muted">Datapacks</dt>
      <dd className="min-w-0 break-words">{detail.packs.length === 0 ? "none" : detail.packs.map((x) => x.name).join(", ")}</dd>
    </dl>
  );
}

export function WorldsCard({
  view,
  online,
  now,
  onIcon,
  onRename,
  onUse,
  onDelete,
  onNew,
}: {
  view: WorldsView;
  online: boolean;
  now: number;
  onIcon: (w: World) => void;
  onRename: (w: World) => void;
  onUse: (w: World) => void;
  onDelete: (w: World) => void;
  onNew: () => void;
}) {
  const [open, setOpen] = useState<string[]>([]);
  const toggle = (n: string) => setOpen((o) => (o.includes(n) ? o.filter((x) => x !== n) : [...o, n]));
  // the reason as text too: a phone has no hover
  const lock = view.locks.new ?? view.locks.use;
  return (
    <Card>
      <div className="mb-4 flex items-center justify-between gap-3">
        <h2 className="heading-pixel text-[0.7rem] text-muted">Worlds</h2>
        <ActionButton kind="main" hint="Make a new world" locked={view.locks.new} onClick={onNew}>
          <Plus className="size-5" /> New world
        </ActionButton>
      </div>
      {lock && <p className="mb-3 text-sm text-muted">{lock[0].toUpperCase() + lock.slice(1)}.</p>}
      {view.busy && <p className="mb-3 text-sm font-bold text-amber">{view.busy}</p>}
      {view.worlds.length === 0 ? (
        <p className="text-sm text-muted">No world on the server yet.</p>
      ) : (
        <ul className="flex flex-col">
          {view.worlds.map((w) => {
            const opened = open.includes(w.name);
            const Chevron = opened ? ChevronDown : ChevronRight;
            return (
              <li key={w.name} className="flex flex-wrap items-center gap-x-4 gap-y-2 py-2 not-last:border-b not-last:border-line">
                <div className="flex min-w-0 basis-full items-center gap-3 sm:flex-1 sm:basis-0">
                <ActionButton hint="Change the icon" aria-label={"Change the icon of " + shownName(w.name)} className="h-12 gap-1 px-1.5" onClick={() => onIcon(w)}>
                  <WorldIcon name={w.name} item={w.item} />
                  <Pencil aria-hidden className="size-3.5 text-muted" />
                </ActionButton>
                <span className="min-w-0 flex-1">
                  <span className="flex items-center gap-1">
                    <span className="truncate font-bold">{shownName(w.name)}</span>
                    <ActionButton hint="Rename this world" locked={view.locks.rename} aria-label={"Rename " + shownName(w.name)} className="size-8 shrink-0 px-0" onClick={() => onRename(w)}>
                      <Pencil aria-hidden className="size-3.5 text-muted" />
                    </ActionButton>
                  </span>
                  <span className="flex flex-wrap gap-x-3 text-sm text-muted tabular-nums">
                    {w.is_new ? (
                      <span>new, not started yet</span>
                    ) : (
                      <Hint short={full(w.modified)} className="inline">
                        <span>{bytes(w.size_bytes)}</span> <span>{whenText(w.modified, now)}</span>
                      </Hint>
                    )}
                  </span>
                </span>
                <ActionButton
                  hint={opened ? "Hide details" : "Show details"}
                  aria-label={(opened ? "Hide" : "Show") + " details of " + shownName(w.name)}
                  aria-expanded={opened}
                  className="size-8 px-0"
                  onClick={() => toggle(w.name)}
                >
                  <Chevron aria-hidden className="size-4" />
                </ActionButton>
                </div>
                {view.details?.[w.name]?.hardcore && <Badge>Hardcore</Badge>}
                {w.selected ? (
                  online ? (
                    <Badge tone="active">Playing</Badge>
                  ) : (
                    <Badge>Next start</Badge>
                  )
                ) : (
                  <span className="flex gap-2">
                    <ActionButton hint="Use this world from the next start" locked={view.locks.use} onClick={() => onUse(w)}>
                      Use
                    </ActionButton>
                    <ActionButton kind="danger" hint="Delete this world" locked={view.locks.delete} onClick={() => onDelete(w)}>
                      Delete
                    </ActionButton>
                  </span>
                )}
                {opened && <Details detail={view.details?.[w.name]} />}
              </li>
            );
          })}
        </ul>
      )}
    </Card>
  );
}
