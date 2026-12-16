import { duration } from "@/lib/format";
import type { Trend } from "@/lib/trend";

// play time per player: the time is the number, the bar only compares
export function PlayerTime({ trend }: { trend: Trend }) {
  const max = Math.max(...trend.players.map((p) => p.seconds), 1);
  return (
    <ul className="flex flex-col gap-2">
      {trend.players.map((p) => (
        <li key={p.name} className="flex items-center gap-3 text-sm">
          <span className="w-20 shrink-0 truncate font-bold sm:w-28">{p.name}</span>
          <span className="h-3 min-w-0 flex-1 bg-raised">
            <span className="block h-full bg-grass" style={{ width: (p.seconds / max) * 100 + "%" }} />
          </span>
          <span className="w-24 shrink-0 text-right tabular-nums text-muted">
            {duration(p.seconds * 1000)} · {p.sessions}x
          </span>
        </li>
      ))}
    </ul>
  );
}
