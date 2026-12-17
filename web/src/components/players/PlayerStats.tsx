import { useState } from "react";

import { Heatmap } from "@/components/trend/Heatmap";
import { PlayerTime } from "@/components/trend/PlayerTime";
import { RangeTabs } from "@/components/trend/RangeTabs";
import { Timeline } from "@/components/trend/Timeline";
import { Card } from "@/components/ui/card";
import { useTrend, type Range } from "@/lib/trend";
import { useNow } from "@/lib/useNow";

// who was on when (timeline), play time per player, busy hours (heatmap)
export function PlayerStats() {
  const [range, setRange] = useState<Range>("week");
  const { trend, error } = useTrend(range);
  const now = useNow();
  return (
    <Card title="Statistics">
      <div className="flex flex-col gap-6">
        <RangeTabs value={range} onChange={setRange} />
        {!trend ? (
          <p className="text-sm text-muted">{error ?? "Loading..."}</p>
        ) : trend.players.length === 0 ? (
          <p className="text-sm text-muted">Nobody played in this time.</p>
        ) : (
          <>
            <Section title="Who was on"><Timeline trend={trend} now={now} /></Section>
            <Section title="Play time"><PlayerTime trend={trend} /></Section>
            <Section title="Busy hours"><Heatmap trend={trend} /></Section>
          </>
        )}
      </div>
    </Card>
  );
}

function Section({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <section>
      <h3 className="mb-2 text-sm font-bold text-muted">{title}</h3>
      {children}
    </section>
  );
}
