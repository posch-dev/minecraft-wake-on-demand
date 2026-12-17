import { AddonsCard } from "@/components/worlds/AddonsCard";
import { useWorldState } from "@/lib/worldSettings";
import { useWorldsOfMine } from "@/lib/useReloadOnStatus";

export function Addons() {
  const { world } = useWorldState();
  const { worlds, key, mine } = useWorldsOfMine(world.id);
  return (
    <div className="mx-auto flex max-w-5xl flex-col gap-4 sm:gap-6">
      {worlds.error && <p className="text-sm font-bold text-amber">{worlds.error}</p>}
      {!worlds.data && !worlds.error && <p role="status" className="text-center text-sm text-muted">Loading...</p>}
      {mine && <AddonsCard key={mine.name} world={mine} locks={worlds.data?.locks ?? {}} refreshKey={key} />}
    </div>
  );
}
