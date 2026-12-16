import { TriangleAlert } from "lucide-react";

import { StateBadge } from "@/components/StateBadge";
import { Card } from "@/components/ui/card";
import { Hint } from "@/components/ui/hint";
import type { ServerState } from "@/data/sample";
import { toneText, type Dashboard } from "@/lib/dashboard";
import { cn } from "@/lib/cn";
import { duration, full } from "@/lib/format";
import { ActionBar } from "./ActionBar";

const states: ServerState[] = ["asleep", "waking", "starting", "online", "stopping"];

// the open session's start while online, the last end while asleep
function since(view: Dashboard) {
  const s = view.history?.last_session;
  if (view.layout === "Online") return s && !s.end ? s.start : undefined;
  return view.status?.state === "asleep" ? s?.end : undefined;
}

// state, how long and the buttons in one row; what needs a look below
export function StateCard({ view, now }: { view: Dashboard; now: number }) {
  const state = (states as string[]).includes(view.status?.state ?? "") ? (view.status!.state as ServerState) : "asleep";
  const from = since(view);
  const by = view.layout === "Online" ? view.history?.last_session?.by : undefined;
  return (
    <Card>
      <div className="flex flex-wrap items-center justify-between gap-x-6 gap-y-4">
        <div className="flex flex-col gap-1">
          <StateBadge state={state} />
          {from && (
            <Hint short={"Since " + full(from)} className="w-fit text-sm text-muted tabular-nums">
              {duration(now - Date.parse(from))}
            </Hint>
          )}
          <p className="text-xs text-muted">{view.transfer ? "Transfer" : "Proxy"}</p>
          {by && <p className="text-sm text-muted">Woken by {by}</p>}
        </div>
        <ActionBar view={view} now={now} />
      </div>
      {view.sub && <p className={cn("mt-4 text-sm", toneText[view.sub.tone])}>{view.sub.text}</p>}
      {view.warnings.length > 0 && (
        <ul className="mt-4 flex flex-col gap-1">
          {view.warnings.map((w) => (
            <li key={w.text} className={cn("flex min-h-11 items-center gap-2 px-2 text-sm font-bold", toneText[w.tone])}>
              <TriangleAlert className="size-4 shrink-0" />
              {w.text}
            </li>
          ))}
        </ul>
      )}
    </Card>
  );
}
