import type { ReactNode } from "react";

import { Badge } from "@/components/ui/badge";
import { Dropdown } from "@/components/ui/dropdown";
import { mayLeave } from "@/lib/leaveGuard";
import { pickWorld, useWorldState, type World } from "@/lib/worldSettings";
import { shownName } from "@/lib/worldName";
import { WorldIcon } from "./WorldIcon";

const itemOf = (w: World) => ({
  value: w.id,
  label: shownName(w.name),
  slot: <WorldIcon name={w.name} item={w.item} />,
  badge: w.playing && <Badge tone="active">Playing</Badge>,
});

// picks the world to edit, never the one to play; asks first when the open page has unsaved changes of the old one (asks)
export function WorldSelect({ asks, onPick, className, children }: { asks: boolean; onPick?: () => void; className?: string; children: ReactNode }) {
  const { world, worlds } = useWorldState();
  const pick = (id: string) => {
    onPick?.();
    const go = () => pickWorld(id);
    if (!asks || mayLeave(go)) go();
  };
  // one world: nothing to pick
  if (worlds.length < 2) return null;
  return (
    <Dropdown label={"World to edit: " + shownName(world.name)} items={worlds.map(itemOf)} value={world.id} onChange={pick} className={className}>
      {children}
    </Dropdown>
  );
}
