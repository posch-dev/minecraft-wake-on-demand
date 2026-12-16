import { Link, Search, Upload } from "lucide-react";
import { useImperativeHandle, useRef, useState, type Ref } from "react";

import { ActionButton } from "@/components/ui/action-button";
import { Card } from "@/components/ui/card";
import { Confirm } from "@/components/ui/confirm";
import { Hint } from "@/components/ui/hint";
import { Switch } from "@/components/ui/switch";
import { api } from "@/lib/api";
import type { Ask } from "@/lib/question";
import { errorText, useLoaded, type PacksView, type Say, type World } from "@/lib/worlds";

import { LinkDialog } from "./LinkDialog";
import { ModrinthDialog } from "./ModrinthDialog";
import { Notice } from "./Notice";

const FILE_LIMIT = 50 * 1024 * 1024;

export interface PacksDrop {
  drop: (files: File[]) => void;
}

// datapacks of the active world: on/off at once, add by link, Modrinth or zip upload, update and remove with a question first; locks = the worlds view's
export function PacksCard({ world, locks, refreshKey, ref }: { world: World; locks: Record<string, string>; refreshKey: string; ref?: Ref<PacksDrop> }) {
  const packs = useLoaded<PacksView>(world.is_new ? null : "/worlds/packs?world=" + encodeURIComponent(world.name) + "&k=" + encodeURIComponent(refreshKey));
  const [say, setSay] = useState<Say | null>(null);
  const [busy, setBusy] = useState(false);
  const [ask, setAsk] = useState<Ask | null>(null);
  const [link, setLink] = useState(false);
  const [modrinth, setModrinth] = useState(false);
  const file = useRef<HTMLInputElement>(null);

  // one call, its result line, then the list again
  const run = async (doing: string, call: () => Promise<{ message?: string } | void>) => {
    setBusy(true);
    setSay({ ok: true, text: doing });
    try {
      const r = await call();
      setSay({ ok: true, text: (r && r.message) || "Done." });
    } catch (e) {
      setSay({ ok: false, text: errorText(e) });
    } finally {
      setBusy(false);
      packs.reload();
    }
  };
  const post = (action: string, body: object) => api.post<{ message?: string }>("/worlds/packs/" + action, { world: world.name, ...body });
  const lock = locks["pack-add"];
  const upload = (f: File) => {
    if (lock) return setSay({ ok: false, text: "Cannot add a datapack: " + lock + "." });
    if (busy) return;
    if (!f.name.endsWith(".zip")) return setSay({ ok: false, text: "The file has to be a .zip." });
    if (f.size > FILE_LIMIT) return setSay({ ok: false, text: "The file is over 50 MB." });
    void run("Uploading " + f.name + "...", () => api.upload<{ message?: string }>("/worlds/packs/upload?world=" + encodeURIComponent(world.name) + "&name=" + encodeURIComponent(f.name), f));
  };

  useImperativeHandle(ref, () => ({ drop: (files) => (files.length === 1 ? upload(files[0]) : setSay({ ok: false, text: "Drop one .zip at a time." })) }));

  const view = packs.data;
  const files = view?.packs.filter((p) => !p.builtin) ?? [];
  const builtin = view?.packs.filter((p) => p.builtin).map((p) => (p.enabled === false ? p.name + " (off)" : p.name)) ?? [];
  const swap = locks["pack-swap"];
  return (
    <Card title="Datapacks">
      <div className="flex flex-col gap-3">
        <Notice say={say} />
        {world.is_new && <p className="text-sm text-muted">Datapacks can be added after the first start.</p>}
        {packs.error && <p className="text-sm font-bold text-amber">{packs.error}</p>}
        {view && files.length === 0 && builtin.length === 0 && <p className="text-sm text-muted">No datapacks in this world.</p>}
        {files.length > 0 && (
          <ul className="flex flex-col">
            {files.map((p) => {
              const latest = view?.updates.find((u) => u.name === p.name && u.available)?.latest;
              return (
                <li key={p.name} className="flex flex-wrap items-center gap-x-3 gap-y-2 py-2 not-last:border-b not-last:border-line">
                  <Switch label={p.name} checked={p.enabled ?? false} disabled={busy} onChange={(on) => void run((on ? "Enabling " : "Disabling ") + p.name + "...", () => post("toggle", { name: p.name, enabled: on }))} />
                  <span className="min-w-0 flex-1 basis-40">
                    <span className="block truncate font-bold">{p.name}</span>
                    {view?.notes[p.name] && <span className="text-sm text-muted">{view.notes[p.name]}</span>}
                  </span>
                  <span className="flex gap-2">
                    {latest && (
                      <ActionButton hint="Update to the newest version" locked={swap} busy={busy} onClick={() => setAsk({ title: "Update datapack?", subject: p.name, text: p.modrinth_version + " → " + latest + "\nThe world is backed up first.", yes: "Update", run: () => void run("Updating " + p.name + "...", () => post("update", { name: p.name })) })}>
                        Update
                      </ActionButton>
                    )}
                    <ActionButton kind="danger" hint="Remove this datapack" locked={swap} busy={busy} onClick={() => setAsk({ title: "Remove datapack?", subject: p.name, text: "The world is backed up first. The file is gone for good.", yes: "Remove", danger: true, run: () => void run("Removing " + p.name + "...", () => post("remove", { name: p.name })) })}>
                      Remove
                    </ActionButton>
                  </span>
                </li>
              );
            })}
          </ul>
        )}
        {builtin.length > 0 && <p className="text-sm text-muted">Built in: {builtin.join(", ")}</p>}
        <div className="flex flex-wrap gap-2">
          <ActionButton hint="Add a datapack from a link" locked={lock} busy={busy} onClick={() => setLink(true)}>
            <Link className="size-5" /> From link
          </ActionButton>
          <ActionButton hint="Browse Modrinth" locked={lock} busy={busy} onClick={() => setModrinth(true)}>
            <Search className="size-5" /> Modrinth
          </ActionButton>
          <Hint short={lock ?? "Upload a .zip from this device"} detail={lock ? undefined : "up to 50 MB, with a pack.mcmeta in the root"} className="inline-flex">
            <ActionButton hint="Upload a .zip from this device" locked={lock} busy={busy} onClick={() => file.current?.click()}>
              <Upload className="size-5" /> Upload zip
            </ActionButton>
          </Hint>
          <input
            ref={file}
            type="file"
            accept=".zip,application/zip"
            hidden
            onChange={(e) => {
              const f = e.target.files?.[0];
              e.target.value = "";
              if (f) upload(f);
            }}
          />
        </div>
      </div>
      <Confirm ask={ask} onClose={() => setAsk(null)} />
      <LinkDialog open={link} onClose={() => setLink(false)} onAdd={(url) => void run("Adding the datapack...", () => post("add-url", { url }))} />
      <ModrinthDialog open={modrinth} onClose={() => setModrinth(false)} world={world.name} packs={view?.packs ?? []} updates={view?.updates ?? []} locks={locks} onChanged={packs.reload} />
    </Card>
  );
}
