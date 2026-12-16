import { Dialog } from "@base-ui/react/dialog";
import { Command } from "cmdk";
import { Archive, Moon, Play, RotateCw, Search, Settings, Square, Zap, type LucideIcon } from "lucide-react";
import { useEffect, useState } from "react";

import { Button } from "@/components/ui/button";
import { Confirm } from "@/components/ui/confirm";
import { PlayerDot } from "@/components/players/PlayerDot";
import { WorldIcon } from "@/components/world/WorldIcon";
import { Hint } from "@/components/ui/hint";
import { nav } from "@/layout/nav";
import { busyText, perform, plan, type Note } from "@/lib/actions";
import { api } from "@/lib/api";
import { useDashboard } from "@/lib/live";
import { fieldHash, goTo, paletteItems, quickKeys, score, type PaletteData, type PaletteItem } from "@/lib/palette";
import type { Ask } from "@/lib/question";
import { useNow } from "@/lib/useNow";
import type { PlayersView } from "@/lib/players";
import { usePopupStack, COVERED } from "@/components/ui/popup-stack";
import { mayLeave } from "@/lib/leaveGuard";
import { pickWorld } from "@/lib/worldSettings";
import type { WorldsView } from "@/lib/worlds";
import { shownName } from "@/lib/worldName";

const NOTE_MS = 8000;
const mac = /Mac|iPhone|iPad/.test(navigator.userAgent);
const shortcut = mac ? "⌘K" : "Ctrl K";

const actionIcon: Record<string, LucideIcon> = { wake: Play, sleep: Moon, stop: Square, restart: RotateCw, "backup-now": Archive };
const iconOf = (i: PaletteItem): LucideIcon =>
  i.kind === "page" ? (nav.find((n) => n.id === i.page)?.icon ?? Search) : i.kind === "setting" ? Settings : (actionIcon[i.id!.split("/")[0]] ?? Zap);

const headCls = "**:[[cmdk-group-heading]]:px-4 **:[[cmdk-group-heading]]:py-1 **:[[cmdk-group-heading]]:text-xs **:[[cmdk-group-heading]]:font-bold **:[[cmdk-group-heading]]:text-muted";

const groups: { kind: PaletteItem["kind"]; title: string }[] = [
  { kind: "page", title: "Pages" },
  { kind: "action", title: "Actions" },
  { kind: "setting", title: "Settings" },
];

// Ctrl/Cmd+K (or the search button): every page, action and setting by name; settings show once you type, a pick jumps there and lights the field
export function Palette() {
  const [open, setOpen] = useState(false);
  const { covered, instant, release, canClose } = usePopupStack(open);
  const [search, setSearch] = useState("");
  const [data, setData] = useState<PaletteData | null>(null);
  const [worlds, setWorlds] = useState<WorldsView["worlds"]>([]);
  const [players, setPlayers] = useState<PlayersView["players"]>([]);
  const [ask, setAsk] = useState<Ask | null>(null);
  const [note, setNote] = useState<(Note & { busy?: boolean }) | null>(null);
  const { view } = useDashboard();
  const now = useNow();

  useEffect(() => {
    const key = (e: KeyboardEvent) => {
      if (e.key.toLowerCase() !== "k" || !(e.ctrlKey || e.metaKey) || e.altKey || e.shiftKey) return;
      e.preventDefault();
      setOpen((o) => !o);
    };
    addEventListener("keydown", key);
    return () => removeEventListener("keydown", key);
  }, []);

  // fresh on every open: the server pages may have become readable since
  useEffect(() => {
    if (!open) return;
    api.get<PaletteData>("/palette").then(setData, () => {});
    // a failed load only drops its own group
    api.get<WorldsView>("/worlds").then((v) => setWorlds(v.worlds), () => setWorlds([]));
    api.get<PlayersView>("/players").then((v) => setPlayers(v.players), () => setPlayers([]));
  }, [open]);

  useEffect(() => {
    if (!note || note.busy) return;
    const id = setTimeout(() => setNote(null), NOTE_MS);
    return () => clearTimeout(id);
  }, [note]);

  const start = (name: string) => {
    const p = plan(name, view?.status);
    const run = async () => {
      setNote({ text: busyText(p.action), busy: true });
      setNote(await perform(p.action));
    };
    if (p.ask) setAsk({ ...p.ask, run: () => void run() });
    else void run();
  };

  // unsaved changes of the open world page ask first, once, before the world changes
  const openWorld = (name: string) => {
    const go = () => (pickWorld(name), goTo("#/game-settings"));
    if (mayLeave(go)) go();
  };

  const pick = (item: PaletteItem) => {
    setOpen(false);
    setSearch("");
    if (item.kind === "action") start(item.id!);
    else goTo(item.kind === "page" ? "#/" + item.page : fieldHash(item.page!, item.id!));
  };

  const q = search.trim().toLowerCase();
  const worldRows = worlds.filter((x) => worlds.length > 1 && shownName(x.name).toLowerCase().includes(shownName(q)));
  const playerRows = players.filter((x) => q !== "" && x.name.toLowerCase().includes(q));
  const items = paletteItems(data, view, nav, now);
  const quick = search.trim() === "" ? quickKeys(items) : [];
  const row = (i: PaletteItem, tile = false) => {
    const Icon = iconOf(i);
    return (
      <Command.Item key={i.key} value={i.key} keywords={[i.label, ...i.keywords]} disabled={!!i.locked} onSelect={() => pick(i)} className={(tile ? "edge min-h-11 flex-1 justify-center " : "min-h-11 justify-between ") + "flex cursor-pointer items-center gap-3 px-4 text-sm data-[disabled=true]:cursor-not-allowed data-[disabled=true]:opacity-50 data-[selected=true]:bg-line"}>
        <span className="flex min-w-0 items-center gap-3">
          <Icon className="size-5 shrink-0" aria-hidden />
          <span className="truncate font-bold">{i.label}</span>
        </span>
        {!tile && <span className="shrink-0 text-xs text-muted">{i.locked ?? i.hint}</span>}
      </Command.Item>
    );
  };
  return (
    <>
      <Hint short="Search pages, settings and actions" detail={shortcut}>
        <Button kind="ghost" className="h-11 px-3" aria-label="Search" onClick={() => setOpen(true)}>
          <Search className="size-5" />
          <kbd className="hidden font-mono text-xs whitespace-nowrap text-muted lg:inline">{shortcut}</kbd>
        </Button>
      </Hint>
      <Dialog.Root open={open} onOpenChange={(o) => (o || canClose()) && setOpen(o)} onOpenChangeComplete={(o) => !o && release()}>
        <Dialog.Portal>
          <Dialog.Backdrop data-covered={covered || undefined} data-instant={instant || undefined} className={"fixed inset-0 z-40 bg-scrim transition-opacity duration-150 data-ending-style:opacity-0 data-starting-style:opacity-0 " + COVERED} />
          <Dialog.Popup data-covered={covered || undefined} data-instant={instant || undefined} inert={covered} className={"edge fixed top-[calc(var(--app-top)+var(--safe-t)+var(--app-h)*0.08)] left-[calc(50%+(var(--safe-l)-var(--safe-r))/2)] z-50 w-[min(36rem,calc(100vw-1rem-var(--safe-l)-var(--safe-r)))] -translate-x-1/2 bg-panel transition-opacity duration-150 data-ending-style:opacity-0 data-starting-style:opacity-0 " + COVERED}>
            <Dialog.Title className="sr-only">Search</Dialog.Title>
            <Command label="Search" loop filter={score}>
              <Command.Input value={search} onValueChange={setSearch} placeholder="Search pages, settings, actions..." className="h-12 w-full border-b-[3px] border-edge bg-ground px-4 text-base outline-none placeholder:text-muted" />
              <Command.List className="max-h-[min(24rem,calc(var(--app-h)*0.6))] overflow-y-auto py-1">
                <Command.Empty className="px-4 py-6 text-center text-sm text-muted">Nothing found.</Command.Empty>
                {quick.length > 0 && (
                  <Command.Group heading="Quick actions" className={headCls}>
                    <div className="flex flex-wrap gap-2 px-4 pb-2">{quick.map((k) => row(items.find((i) => i.key === k)!, true))}</div>
                  </Command.Group>
                )}
                {groups.map((g) => (
                  <Command.Group key={g.kind} heading={g.title} className={headCls}>
                    {(g.kind !== "setting" || search.trim() !== "") &&
                      items
                        .filter((i) => i.kind === g.kind)
                        .filter((i) => !quick.includes(i.key))
                        .filter((i) => search.trim() !== "" || !i.key.startsWith("action:wake-suspend/"))
                        .map((i) => row(i))}
                  </Command.Group>
                ))}
                {worldRows.length > 0 && (
                  <Command.Group heading="Worlds" className={headCls}>
                    {worldRows.map((x) => (
                      <Command.Item key={x.name} value={"world:" + x.name} keywords={[shownName(x.name)]} onSelect={() => (setOpen(false), setSearch(""), openWorld(x.name))} className="flex min-h-11 cursor-pointer items-center gap-3 px-4 text-sm data-[selected=true]:bg-line">
                        <WorldIcon name={x.name} item={x.item} />
                        <span className="min-w-0 truncate font-bold">{shownName(x.name)}</span>
                      </Command.Item>
                    ))}
                  </Command.Group>
                )}
                {playerRows.length > 0 && (
                  <Command.Group heading="Players" className={headCls}>
                    {playerRows.map((x) => (
                      <Command.Item key={x.name} value={"player:" + x.name} keywords={[x.name]} onSelect={() => (setOpen(false), setSearch(""), goTo("#/players?open=" + encodeURIComponent(x.name)))} className="flex min-h-11 cursor-pointer items-center gap-3 px-4 text-sm data-[selected=true]:bg-line">
                        <PlayerDot uuid={x.uuid} color={x.color} offline={!x.online} />
                        <span className="min-w-0 truncate font-bold">{x.name}</span>
                      </Command.Item>
                    ))}
                  </Command.Group>
                )}
              </Command.List>
            </Command>
          </Dialog.Popup>
        </Dialog.Portal>
      </Dialog.Root>
      <Confirm ask={ask} onClose={() => setAsk(null)} />
      {note && (
        <p role="status" className={"edge fixed right-3 bottom-3 z-50 max-w-[calc(100vw-1.5rem)] bg-raised px-4 py-3 text-sm font-bold " + (note.bad ? "text-blood" : "text-ink")}>
          {note.text}
        </p>
      )}
    </>
  );
}
