import { Minus, Plus } from "lucide-react";
import { useState } from "react";

import { Hint } from "@/components/ui/hint";
import { Modal } from "@/components/ui/modal";
import { TextField } from "@/components/ui/text-field";
import { WorldIcon } from "@/components/world/WorldIcon";
import { api } from "@/lib/api";
import { cn } from "@/lib/cn";
import { bestVariant, pickerGroups, useWorldItems, type Tile, type WorldItem } from "@/lib/worldItems";
import { errorText, type World } from "@/lib/worlds";
import { shownName } from "@/lib/worldName";

// picks the item of a world like in the creative inventory; a tap saves it
export function WorldIconDialog({ world, worlds, onClose, onDone, onPick }: { world: World | null; worlds: World[]; onClose: () => void; onDone: () => void; onPick?: (item: string) => void }) {
  return (
    <Modal open={!!world} title="World icon" onClose={onClose} className="h-[min(44rem,calc(var(--app-h)-2rem-var(--safe-t)-var(--safe-b)))] w-[min(42rem,calc(100vw-2rem-var(--safe-l)-var(--safe-r)))]">
      {world && <Picker world={world} worlds={worlds} onDone={onDone} onPick={onPick} />}
    </Modal>
  );
}

// onPick = the world does not exist yet: hand the item back instead of saving it
function Picker({ world, worlds, onDone, onPick }: { world: World; worlds: World[]; onDone: () => void; onPick?: (item: string) => void }) {
  const items = useWorldItems()?.items ?? [];
  const [search, setSearch] = useState("");
  const [opened, setOpened] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string>();

  const choose = async (item: WorldItem) => {
    if (item.id === world.item) return onDone();
    if (onPick) return onPick(item.id);
    setBusy(true);
    setError(undefined);
    try {
      await api.post("/worlds/item", { name: world.name, item: item.id });
      onDone();
    } catch (e) {
      setError(errorText(e));
    } finally {
      setBusy(false);
    }
  };
  const toggle = (family: string) => setOpened((o) => (o.includes(family) ? o.filter((f) => f !== family) : [...o, family]));
  const one = (item: WorldItem, inFamily?: boolean) => {
    const owner = worlds.find((w) => w.name !== world.name && w.item === item.id);
    return owner ? <TakenSlot key={item.id} item={item} owner={shownName(owner.name)} /> : <ItemSlot key={item.id} item={item} current={item.id === world.item} inFamily={inFamily} busy={busy} onPick={() => void choose(item)} />;
  };
  const tile = (t: Tile) => {
    if (!t.family) return one(t.items[0]);
    const open = opened.includes(t.family);
    return [<FamilySlot key={t.family} family={t.family} items={t.items} current={world.item} open={open} onToggle={() => toggle(t.family!)} />, ...(open ? t.items.map((i) => one(i, true)) : [])];
  };

  const groups = pickerGroups(items, search);
  return (
    <>
      <div className="sticky top-0 z-10 -mx-1 bg-panel px-1 pb-3">
        <p className="mb-2 flex items-center gap-2 font-bold">
          <WorldIcon name={world.name} item={world.item} />
          <span className="truncate">{shownName(world.name)}</span>
        </p>
        <TextField label="Search items" hideLabel placeholder="Search" type="search" value={search} onChange={(e) => setSearch(e.target.value)} autoComplete="off" spellCheck={false} />
        {error && (
          <p role="alert" className="mt-2 text-sm font-bold text-blood">
            {error}
          </p>
        )}
      </div>
      {groups.length === 0 && <p className="text-sm text-muted">Nothing found.</p>}
      {groups.map((g) => (
        <section key={g.title} aria-label={g.title} className="mb-4">
          <h3 className="mb-1.5 text-sm font-bold text-muted">{g.title}</h3>
          <div className="flex flex-wrap gap-1">{g.tiles.map(tile)}</div>
        </section>
      ))}
    </>
  );
}

const slot = "edge edge-pressed relative flex h-12 min-w-12 items-center justify-center gap-1.5 px-1 text-xs font-bold";
const active = "border-grass";

// the picture, or the name: initials say too little here
function Face({ item, label = item.label, className }: { item: WorldItem; label?: string; className?: string }) {
  return item.texture ? <WorldIcon name={label} item={item.id} className={className} /> : <span className={cn("px-1.5", className)}>{label}</span>;
}

function ItemSlot({ item, current, inFamily, busy, onPick }: { item: WorldItem; current: boolean; inFamily?: boolean; busy: boolean; onPick: () => void }) {
  return (
    <Hint short={item.label} className="inline-flex" wraps="button">
      <button type="button" aria-label={item.label} aria-pressed={current} disabled={busy} onClick={onPick} className={cn(slot, "cursor-pointer hover:bg-line", inFamily ? "bg-raised" : "bg-ground", current && active)}>
        <Face item={item} />
      </button>
    </Hint>
  );
}

function TakenSlot({ item, owner }: { item: WorldItem; owner: string }) {
  return (
    <button type="button" disabled aria-label={item.label + ", used by " + owner} className={cn(slot, "max-w-64 cursor-not-allowed bg-ground text-muted")}>
      <Face item={item} className="opacity-40 grayscale" />
      <span className="truncate pr-1.5">{owner}</span>
    </button>
  );
}

function FamilySlot({ family, items, current, open, onToggle }: { family: string; items: WorldItem[]; current?: string; open: boolean; onToggle: () => void }) {
  const mine = items.find((i) => i.id === current);
  const Sign = open ? Minus : Plus;
  return (
    <Hint short={family} className="inline-flex" wraps="button">
      <button type="button" aria-label={family + ", " + items.length + " kinds"} aria-expanded={open} onClick={onToggle} className={cn(slot, "cursor-pointer bg-ground hover:bg-line", mine && !open && active)}>
        <Face item={mine ?? bestVariant(items)} label={family} className={items[0].texture ? undefined : "pr-5"} />
        <Sign aria-hidden className="absolute right-0 bottom-0 size-4 bg-raised" strokeWidth={4} />
      </button>
    </Hint>
  );
}
