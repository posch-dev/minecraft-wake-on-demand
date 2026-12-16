import { Search } from "lucide-react";
import { useState } from "react";

import { ActionButton } from "@/components/ui/action-button";
import { Card } from "@/components/ui/card";
import { Confirm } from "@/components/ui/confirm";
import { api } from "@/lib/api";
import type { Ask } from "@/lib/question";
import { errorText, useLoaded, type Pack, type Say, type World } from "@/lib/worlds";

import { ModrinthDialog } from "./ModrinthDialog";
import { Notice } from "./Notice";

export function AddonsCard({ world, locks, refreshKey }: { world: World; locks: Record<string, string>; refreshKey: string }) {
  const list = useLoaded<Pack[]>(world.is_new ? null : "/worlds/addons?world=" + encodeURIComponent(world.name) + "&k=" + encodeURIComponent(refreshKey));
  const [say, setSay] = useState<Say | null>(null);
  const [changed, setChanged] = useState(false);
  const [busy, setBusy] = useState(false);
  const [ask, setAsk] = useState<Ask | null>(null);
  const [modrinth, setModrinth] = useState(false);

  const remove = async (name: string) => {
    setBusy(true);
    setSay({ ok: true, text: "Removing " + name + "..." });
    try {
      await api.post("/worlds/addons/remove", { world: world.name, name });
      setSay({ ok: true, text: "Removed." });
      setChanged(true);
    } catch (e) {
      setSay({ ok: false, text: errorText(e) });
    } finally {
      setBusy(false);
      list.reload();
    }
  };

  const jars = list.data ?? [];
  return (
    <Card title="Plugins and mods">
      <div className="flex flex-col gap-3">
        <Notice say={say} />
        {changed && <p className="text-sm font-bold text-amber">Active after the next start.</p>}
        {world.is_new && <p className="text-sm text-muted">Plugins and mods can be added after the first start.</p>}
        {!world.is_new && !list.data && !list.error && <p role="status" className="text-sm text-muted">Loading...</p>}
        {list.error && <p className="text-sm font-bold text-amber">{list.error}</p>}
        {list.data && jars.length === 0 && <p className="text-sm text-muted">No plugins or mods in this world.</p>}
        {jars.length > 0 && (
          <ul className="flex flex-col">
            {jars.map((p) => (
              <li key={p.name} className="flex flex-wrap items-center gap-x-3 gap-y-2 py-2 not-last:border-b not-last:border-line">
                <span className="min-w-0 flex-1 basis-40">
                  <span className="block truncate font-bold">{p.name}</span>
                  <span className="text-sm text-muted">{p.modrinth_slug ? "Modrinth: " + (p.modrinth_name ?? p.modrinth_slug) + " " + p.modrinth_version : "Not from Modrinth"}</span>
                </span>
                <ActionButton kind="danger" hint={"Remove " + p.name} locked={locks["pack-swap"]} busy={busy} onClick={() => setAsk({ title: "Remove?", subject: p.name, text: "The world is backed up first. The file is gone for good.", yes: "Remove", danger: true, run: () => void remove(p.name) })}>
                  Remove
                </ActionButton>
              </li>
            ))}
          </ul>
        )}
        <div className="flex flex-wrap gap-2">
          <ActionButton hint="Browse Modrinth" locked={locks["pack-add"]} busy={busy} onClick={() => setModrinth(true)}>
            <Search className="size-5" /> Modrinth
          </ActionButton>
        </div>
      </div>
      <Confirm ask={ask} onClose={() => setAsk(null)} />
      <ModrinthDialog
        open={modrinth}
        onClose={() => setModrinth(false)}
        world={world.name}
        addon
        packs={jars}
        updates={[]}
        locks={locks}
        onChanged={() => {
          setChanged(true);
          list.reload();
        }}
      />
    </Card>
  );
}
