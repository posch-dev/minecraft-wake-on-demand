import { Hint } from "@/components/ui/hint";
import { duration } from "@/lib/format";
import { rangeEnd, span, type Trend } from "@/lib/trend";

import { exact, bucketName } from "./when";

const MAX_ROWS = 10;

export function Timeline({ trend, now }: { trend: Trend; now: number }) {
  const [from, to] = [new Date(trend.from).getTime(), rangeEnd(trend)];
  const names = trend.players.slice(0, MAX_ROWS).map((p) => p.name);
  return (
    <div>
      <ul className="flex flex-col gap-1">
        {names.map((n) => (
          <li key={n} className="flex items-center gap-3">
            <span className="w-20 shrink-0 truncate text-sm font-bold sm:w-28">{n}</span>
            <span className="relative h-5 min-w-0 flex-1 bg-raised">
              {trend.sessions
                .filter((s) => s.name.toLowerCase() === n.toLowerCase())
                .map((s, i) => {
                  const [a, b] = [new Date(s.start).getTime(), s.end ? new Date(s.end).getTime() : now];
                  const { left, width } = span(a, b, from, to);
                  return (
                    <span key={i} className="absolute inset-y-0" style={{ left: left + "%", width: width + "%" }}>
                      <Hint short={n} detail={`${exact(a)} to ${s.end ? exact(b) : "now"}\n${duration(b - a)}`} className="block h-full bg-grass">
                        <span className="block h-full" />
                      </Hint>
                    </span>
                  );
                })}
            </span>
          </li>
        ))}
      </ul>
      <div className="mt-1 flex justify-between pl-[calc(5rem+0.75rem)] text-xs text-muted tabular-nums sm:pl-[calc(7rem+0.75rem)]">
        <span>{bucketName(from, trend.bucket_seconds)}</span>
        <span>{bucketName(to, trend.bucket_seconds)}</span>
      </div>
    </div>
  );
}
