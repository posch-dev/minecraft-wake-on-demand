import { SwitchField } from "@/components/ui/switch-field";
import { wakeAction, type PlayerAction } from "@/lib/players";

// wake right, whoever is on no list shows the default
export function WakePick({ wake, wakeListed, onSet }: { wake: boolean | null; wakeListed: boolean; onSet: (a: PlayerAction) => void }) {
  return <SwitchField label="Can wake" info="Whether this player can wake the sleeping server. Without an entry the server default counts." checked={wake ?? !wakeListed} onChange={(on) => onSet(wakeAction(on, wakeListed))} />;
}
