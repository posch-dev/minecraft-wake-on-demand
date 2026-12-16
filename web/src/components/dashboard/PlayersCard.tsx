import { PlayerDot } from "@/components/players/PlayerDot";
import { Badge } from "@/components/ui/badge";
import { Card } from "@/components/ui/card";
import { Hint } from "@/components/ui/hint";
import type { Dashboard } from "@/lib/dashboard";
import { clock, duration, full } from "@/lib/format";

export function PlayersCard({ view, now, className }: { view: Dashboard; now: number; className?: string }) {
  const players = view.players;
  return (
    <Card className={className}>
      <div className="mb-4 flex items-baseline justify-between">
        <h2 className="heading-pixel text-[0.7rem] text-muted">Players</h2>
        <span className="heading-pixel text-2xl tabular-nums">
          {players.length}
          {view.max_players !== undefined && <span className="text-sm text-muted">/{view.max_players}</span>}
        </span>
      </div>
      {players.length === 0 ? (
        <p className="text-sm text-muted">Nobody online</p>
      ) : (
        <ul className="flex flex-col gap-1">
          {players.map((p) => (
            <li key={p.name}>
              <Hint short={p.name} detail={[p.since && "Joined at " + clock(p.since) + (p.new ? ", first time here" : ""), p.color && "Locator bar colour " + p.color].filter(Boolean).join("\n") || undefined} className="flex min-h-11 items-center gap-3 px-2 hover:bg-line">
                <PlayerDot uuid={p.uuid} color={p.color} />
                <span className="flex-1 truncate font-bold">{p.name}</span>
                {p.new && <Badge>New</Badge>}
                {p.since && (
                  <span className="text-sm text-muted tabular-nums" title={full(p.since)}>
                    {duration(now - Date.parse(p.since))}
                  </span>
                )}
              </Hint>
            </li>
          ))}
        </ul>
      )}
    </Card>
  );
}
