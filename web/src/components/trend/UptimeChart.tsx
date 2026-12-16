import { Hint } from "@/components/ui/hint";
import { duration } from "@/lib/format";
import type { Trend } from "@/lib/trend";

import { bucketName, exact } from "./when";

// one bar per bucket = online time, a blue pip under it = the server was woken in that bucket
export function UptimeChart({ trend }: { trend: Trend }) {
  const max = Math.max(...trend.online_buckets, 1);
  const start = new Date(trend.from).getTime();
  const at = (i: number) => start + i * trend.bucket_seconds * 1000;
  const last = trend.online_buckets.length - 1;
  const gap = trend.online_buckets.length <= 7 ? "gap-2" : "gap-px sm:gap-0.5";
  return (
    <div role="img" aria-label={`Server online ${duration(trend.online_seconds * 1000)}, woken ${trend.wakes} times`}>
      <p className="mb-2 flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-muted">
        <span>Online time per {trend.bucket_seconds < 86400 ? "hour" : "day"}</span>
        <span className="flex items-center gap-1.5"><span className="size-2 bg-grass" />Online</span>
        <span className="flex items-center gap-1.5"><span className="size-2 bg-sky" />Woken</span>
      </p>
      <ul className={"flex h-24 items-end " + gap}>
        {trend.online_buckets.map((s, i) => (
          <li key={i} className="flex h-full min-w-0 flex-1 flex-col justify-end">
            <Hint short={bucketName(at(i), trend.bucket_seconds)} detail={`${exact(at(i))}\n${s > 0 ? duration(s * 1000) + " online" : "asleep"}${trend.wake_buckets[i] ? `, woken ${trend.wake_buckets[i]}x` : ""}`} className="flex h-full flex-col justify-end">
              <span className="block min-h-px bg-grass" style={{ height: (s / max) * 100 + "%" }} />
            </Hint>
          </li>
        ))}
      </ul>
      <ul className={"flex h-2 " + gap} aria-hidden>
        {trend.wake_buckets.map((w, i) => (
          <li key={i} className="flex min-w-0 flex-1 justify-center">
            {w > 0 && <span className="size-1.5 bg-sky" />}
          </li>
        ))}
      </ul>
      <div className="mt-1 flex justify-between text-xs text-muted tabular-nums">
        <span>{bucketName(at(0), trend.bucket_seconds)}</span>
        <span>{bucketName(at(last), trend.bucket_seconds)}</span>
      </div>
    </div>
  );
}
