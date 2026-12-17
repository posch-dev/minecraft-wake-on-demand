import { SwitchField } from "@/components/ui/switch-field";
import { cn } from "@/lib/cn";
import type { PlayerAction, PlayerRight } from "@/lib/players";

interface Acts {
  yes: PlayerAction;
  no: PlayerAction;
}

// orange = saved, not applied before the next start
const PENDING = "[--off:var(--color-amber)] [--on:var(--color-amber)]";

export function RightPick({ label, right, acts, onSet }: { label: string; right: PlayerRight; acts: Acts; onSet: (a: PlayerAction) => void }) {
  return (
    <div className={cn(right.waiting && PENDING)}>
      <SwitchField label={label} checked={right.on} onChange={(on) => onSet(on ? acts.yes : acts.no)} />
      {right.waiting && <p className="text-xs font-bold text-amber">Waits for restart</p>}
    </div>
  );
}
