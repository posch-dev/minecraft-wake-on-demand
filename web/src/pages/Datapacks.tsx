import { useRef } from "react";

import { DropZone } from "@/components/ui/drop-zone";
import { PacksCard, type PacksDrop } from "@/components/worlds/PacksCard";
import { useWorldState } from "@/lib/worldSettings";
import { useWorldsOfMine } from "@/lib/useReloadOnStatus";

export function Datapacks() {
  const { world } = useWorldState();
  const { worlds, key, mine } = useWorldsOfMine(world.id);
  const packs = useRef<PacksDrop>(null);
  return (
    <DropZone onFiles={(files) => packs.current?.drop(files)} label="Drop a datapack .zip here to add it">
      <div className="mx-auto flex max-w-5xl flex-col gap-4 sm:gap-6">
        {worlds.error && <p className="text-sm font-bold text-amber">{worlds.error}</p>}
        {mine && <PacksCard ref={packs} key={mine.name} world={mine} locks={worlds.data?.locks ?? {}} refreshKey={key} />}
      </div>
    </DropZone>
  );
}
