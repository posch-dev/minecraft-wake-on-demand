import { Card } from "@/components/ui/card";
import { Hint } from "@/components/ui/hint";
import type { Dashboard } from "@/lib/dashboard";
import { clock, compact, duration, full, whenText } from "@/lib/format";

export function SessionCard({ view, now, className }: { view: Dashboard; now: number; className?: string }) {
  const s = view.history?.last_session;
  const players = Object.entries(s?.players ?? {}).sort((a, b) => b[1] - a[1]);
  return (
    <Card title="Last session" className={className}>
      {!s?.end ? (
        <p className="text-sm text-muted">No session yet</p>
      ) : (
        <div className="flex flex-col gap-3">
          <Hint short={full(s.start) + " to " + full(s.end)} className="heading-pixel w-fit text-2xl tabular-nums">
            {duration(Date.parse(s.end) - Date.parse(s.start))}
          </Hint>
          <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-sm tabular-nums">
            <Fact label="Started" value={whenText(s.start, now)} />
            <Fact label="Ended" value={clock(s.end)} />
            <Fact label="Woken by" value={s.by || "someone"} />
            {s.boot_seconds !== undefined && <Fact label="Boot" value={Math.round(s.boot_seconds) + "s"} />}
          </dl>
          {players.length > 0 && (
            <ul className="flex flex-wrap gap-x-4 gap-y-1 text-sm">
              {players.map(([name, seconds]) => (
                <li key={name} className="tabular-nums">
                  <span className="font-bold">{name}</span> <span className="text-muted">{compact(seconds)}</span>
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
    </Card>
  );
}

function Fact({ label, value }: { label: string; value: string }) {
  return (
    <>
      <dt className="text-muted">{label}</dt>
      <dd className="font-bold">{value}</dd>
    </>
  );
}
