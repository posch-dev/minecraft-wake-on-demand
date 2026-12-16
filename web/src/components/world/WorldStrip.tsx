import { Badge } from "@/components/ui/badge";
import { useWorldState } from "@/lib/worldSettings";
import { shownName } from "@/lib/worldName";
import { WorldIcon } from "./WorldIcon";
import { WorldSelect } from "./WorldSelect";

const frame = "edge edge-pressed bg-ground";

// on top of every world page: which world the page edits; on the phone it is the dropdown itself
export function WorldStrip() {
  const { world, worlds } = useWorldState();
  if (worlds.length < 2) return null;
  const note = world.playing ? null : "Applies when you switch to this world";
  const text = (
    <>
      <WorldIcon name={world.name} item={world.item} />
      <span className="flex min-w-0 flex-col md:flex-row md:items-center md:gap-3">
        <span className="truncate">
          <span className="font-normal text-muted">Editing: </span>
          {shownName(world.name)}
        </span>
        {note && <span className="text-xs font-normal text-muted">{note}</span>}
      </span>
      {world.playing && <Badge tone="active">Playing</Badge>}
    </>
  );
  return (
    <div className="pad-x shrink-0 border-b-[3px] border-edge bg-panel py-2 [[data-short]_&]:hidden">
      <WorldSelect asks className={frame + " h-14 md:hidden"}>{text}</WorldSelect>
      <div className={frame + " hidden h-12 items-center gap-3 px-3 text-sm font-bold md:flex"}>{text}</div>
    </div>
  );
}
