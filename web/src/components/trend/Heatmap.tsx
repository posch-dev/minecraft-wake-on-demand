import { Hint } from "@/components/ui/hint";
import { compact } from "@/lib/format";
import { heatPercent, weekday, type Trend } from "@/lib/trend";

const pad = (h: number) => String(h).padStart(2, "0") + ":00";

// weekday x hour, the darker the more player time; server local time
export function Heatmap({ trend }: { trend: Trend }) {
  const max = Math.max(...trend.heat, 0);
  return (
    <div role="img" aria-label="Player time by weekday and hour" className="grid grid-cols-[auto_repeat(24,minmax(0,1fr))] gap-px text-xs text-muted">
      <span />
      {Array.from({ length: 24 }, (_, h) => (
        <span key={h} className="text-center tabular-nums">
          {h % 6 === 0 ? h : ""}
        </span>
      ))}
      {Array.from({ length: 7 }, (_, d) => [
        <span key={"l" + d} className="pr-2 leading-4">
          {weekday(d)}
        </span>,
        ...Array.from({ length: 24 }, (_, h) => {
          const v = trend.heat[d * 24 + h] ?? 0;
          const pct = heatPercent(v, max);
          return (
            <Hint key={d * 24 + h} short={`${weekday(d)} ${pad(h)}`} detail={v > 0 ? compact(v) + " player time" : "nobody"} className="block h-4 bg-raised">
              <span className="block h-full" style={pct ? { backgroundColor: `color-mix(in oklab, var(--color-grass) ${pct}%, var(--color-raised))` } : undefined} />
            </Hint>
          );
        }),
      ])}
    </div>
  );
}
