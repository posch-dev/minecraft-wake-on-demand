import { useState } from "react";

import { RangeTabs } from "@/components/trend/RangeTabs";
import { UptimeChart } from "@/components/trend/UptimeChart";
import { Card } from "@/components/ui/card";
import { Hint } from "@/components/ui/hint";
import { cn } from "@/lib/cn";
import { duration } from "@/lib/format";
import { useTrend, type Range } from "@/lib/trend";

// how long it ran, slept and was woken: three labelled numbers and the chart, the old numbers stay while a new range loads
export function HistoryCard() {
  const [range, setRange] = useState<Range>("week");
  const { trend, error, loading } = useTrend(range);
  return (
    <Card title="History">
      <div className="flex flex-col gap-4">
        <RangeTabs value={range} onChange={setRange} />
        {!trend ? (
          <p className="h-40 text-sm text-muted">{error ?? "Loading..."}</p>
        ) : (
          <div className={cn("flex flex-col gap-4 transition-opacity", loading && "opacity-50")} aria-busy={loading}>
            <ul className="grid grid-cols-3 gap-3">
              <Stat label="Time saved" value={duration(trend.saved_seconds * 1000)} sub={trend.saved_kwh === undefined ? undefined : trend.saved_kwh + " kWh"} hint="Estimated time saved" detail="Time the server slept, since McWOD has records. A server that never sleeps would have run all of it." tone="text-grass-hi" />
              <Stat label="Online" value={duration(trend.online_seconds * 1000)} hint="Time the server was online" />
              <Stat label="Wakes" value={String(trend.wakes)} hint="Times McWOD woke the server" />
            </ul>
            <UptimeChart trend={trend} />
          </div>
        )}
      </div>
    </Card>
  );
}

function Stat({ label, value, sub, hint, detail, tone = "" }: { label: string; value: string; sub?: string; hint: string; detail?: string; tone?: string }) {
  return (
    <li>
      <Hint short={hint} detail={detail} className="flex flex-col gap-1">
        <span className="text-xs text-muted">{label}</span>
        <span className={cn("heading-pixel text-lg tabular-nums sm:text-2xl", tone)}>{value}</span>
        {sub && <span className="text-xs text-muted tabular-nums">{sub}</span>}
      </Hint>
    </li>
  );
}
