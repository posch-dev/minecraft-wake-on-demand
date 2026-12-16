import { ChevronDown, Download, Search, X } from "lucide-react";
import { useEffect, useRef, useState } from "react";

import { ActionButton } from "@/components/ui/action-button";
import { Button } from "@/components/ui/button";
import { Confirm } from "@/components/ui/confirm";
import { Modal } from "@/components/ui/modal";
import type { Ask } from "@/lib/question";
import { api } from "@/lib/api";
import { categoryLabel, CATEGORY_GROUPS, downloadsText, effectiveSort, projectUrl, SORTS, useDebounced, useStore, type Sort } from "@/lib/store";
import type { Hit, Pack, PackUpdate } from "@/lib/worlds";

import { Installed } from "./Installed";
import { StoreRow } from "./StoreRow";
import { useRowAction } from "./useRowAction";

interface Props {
  open: boolean;
  onClose: () => void;
  world: string;
  // plugins and mods instead of datapacks
  addon?: boolean;
  packs: Pick<Pack, "modrinth_slug">[];
  updates: PackUpdate[];
  locks: Record<string, string>;
  onChanged: () => void;
}

const chip = "edge h-9 shrink-0 px-3 text-sm font-bold whitespace-nowrap select-none focus-visible:outline-sky";

export function ModrinthDialog({ open, onClose, world, addon, packs, updates, locks, onChanged }: Props) {
  const noun = addon ? "plugins and mods" : "datapacks";
  const [text, setText] = useState("");
  const [sort, setSort] = useState<Sort>("downloads");
  const [category, setCategory] = useState<string | null>(null);
  const [filters, setFilters] = useState(false);
  const input = useRef<HTMLInputElement>(null);
  const shown = effectiveSort(sort, text);
  const store = useStore(useDebounced(text.trim()), sort, category, addon ? "/worlds/addon-search?world=" + encodeURIComponent(world) : undefined);
  const installed = new Set(packs.map((p) => p.modrinth_slug?.toLowerCase()));
  const due = updates.filter((u) => u.available);
  return (
    <Modal open={open} title={"Modrinth " + noun} onClose={onClose} initialFocus={input} className="h-[min(44rem,calc(var(--app-h)-2rem-var(--safe-t)-var(--safe-b)))] w-[min(40rem,calc(100vw-2rem-var(--safe-l)-var(--safe-r)))]">
      <div className="sticky -top-2 z-10 -mx-4 -mt-2 flex flex-col gap-2 bg-panel px-4 pt-2 pb-3 sm:-mx-5 sm:px-5">
        <label className="edge flex h-12 items-center gap-2 bg-ground px-3 focus-within:outline-2 focus-within:outline-sky">
          <Search className="size-5 shrink-0 text-muted" />
          <input ref={input} type="search" aria-label={"Search " + noun} placeholder={"Search " + noun} value={text} onChange={(e) => setText(e.target.value)} autoComplete="off" spellCheck={false} className="min-w-0 flex-1 bg-transparent font-mono text-base text-ink outline-none placeholder:text-muted" />
        </label>
        <div role="group" aria-label="Sort by" className="flex gap-2 overflow-x-auto">
          {SORTS.map((s) => (
            <button key={s.id} type="button" aria-pressed={shown === s.id} disabled={s.id === "relevance" && text.trim() === ""} onClick={() => setSort(s.id)} className={chip + " aria-pressed:bg-grass aria-pressed:text-on-solid disabled:cursor-not-allowed disabled:opacity-40"}>
              {s.label}
            </button>
          ))}
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <button type="button" aria-expanded={filters} aria-controls="modrinth-filters" onClick={() => setFilters(!filters)} className={chip + " flex items-center gap-1.5 bg-ground"}>
            Filters{category ? " (1)" : ""}
            <ChevronDown aria-hidden className={"size-4 " + (filters ? "rotate-180" : "")} />
          </button>
          {category && (
            <button type="button" aria-label={"Remove filter " + categoryLabel(category)} onClick={() => setCategory(null)} className={chip + " flex h-8 items-center gap-1.5 bg-sky text-on-solid"}>
              {categoryLabel(category)}
              <X aria-hidden className="size-4" />
            </button>
          )}
          {category && (
            <button type="button" onClick={() => setCategory(null)} className="text-sm font-bold underline focus-visible:outline-sky">
              Clear all
            </button>
          )}
        </div>
        {filters && (
          <div id="modrinth-filters" className="flex max-h-48 flex-col gap-2 overflow-y-auto sm:max-h-none">
            {CATEGORY_GROUPS.map((g) => (
              <div key={g.title} role="group" aria-label={g.title}>
                <h3 className="mb-1 text-xs font-bold text-muted">{g.title}</h3>
                <div className="flex flex-wrap gap-2">
                  {g.items.map((c) => (
                    <button key={c} type="button" aria-pressed={category === c} onClick={() => setCategory(category === c ? null : c)} className={chip + " h-8 bg-ground aria-pressed:bg-sky aria-pressed:text-on-solid"}>
                      {categoryLabel(c)}
                    </button>
                  ))}
                </div>
              </div>
            ))}
          </div>
        )}
      </div>
      {due.length > 0 && (
        <section aria-label="Updates" className="mb-3">
          <h3 className="heading-pixel mb-1 text-[0.6rem] text-amber">{due.length === 1 ? "1 update" : due.length + " updates"}</h3>
          <ul>
            {due.map((u) => (
              <UpdateRow key={u.name} u={u} world={world} icon={store.hits.find((h) => h.slug === u.slug)?.icon_url} lock={locks["pack-swap"]} onChanged={onChanged} />
            ))}
          </ul>
        </section>
      )}
      <ul>
        {store.hits.map((h) => (
          <HitRow key={h.slug} h={h} world={world} addon={addon} installed={installed.has(h.slug.toLowerCase())} lock={locks["pack-add"]} onChanged={onChanged} />
        ))}
      </ul>
      {store.error && (
        <p role="alert" className="my-3 text-sm font-bold text-blood">
          {store.error} <button type="button" onClick={store.more} className="underline focus-visible:outline-sky">Try again</button>
        </p>
      )}
      {!store.loading && !store.error && store.hits.length === 0 && <p className="text-sm text-muted">No {addon ? "plugin or mod" : "datapack"} found for this server version.</p>}
      {store.loading && <p role="status" className="py-3 text-center text-sm text-muted">Loading...</p>}
      <More active={!store.loading && !store.done} load={store.more} />
    </Modal>
  );
}

// next page when this scrolls into view; a button too, for keyboards
function More({ active, load }: { active: boolean; load: () => void }) {
  const end = useRef<HTMLButtonElement>(null);
  useEffect(() => {
    if (!active || !end.current) return;
    const seen = new IntersectionObserver((e) => e[0]?.isIntersecting && load());
    seen.observe(end.current);
    return () => seen.disconnect();
  }, [active, load]);
  return active ? (
    <Button ref={end} kind="ghost" onClick={load} className="mx-auto">
      Show more
    </Button>
  ) : null;
}

function HitRow({ h, world, addon, installed, lock, onChanged }: { h: Hit; world: string; addon?: boolean; installed: boolean; lock?: string; onChanged: () => void }) {
  const add = useRowAction(onChanged);
  const plan = useRowAction(() => {});
  const [ask, setAsk] = useState<Ask | null>(null);
  const post = () => void add.run(() => api.post(addon ? "/worlds/addons/add" : "/worlds/packs/add-modrinth", { world, slug: h.slug }));
  // plugins and mods bring what they require: say so before it lands in the world
  const start = () =>
    addon
      ? void plan.run(async () => {
          const jars = await api.get<string[]>("/worlds/addon-plan?world=" + encodeURIComponent(world) + "&slug=" + encodeURIComponent(h.slug));
          if (jars.length < 2) return post();
          setAsk({ title: "Add plugin or mod?", subject: h.name, text: "Installs also: " + jars.slice(0, -1).join(", "), yes: "Add", run: post });
        })
      : post();
  return (
    <>
      <StoreRow
        icon={h.icon_url}
        title={h.name}
        href={projectUrl(h.slug, addon)}
        small={
          <>
            by {h.author} · <span className="tabular-nums">{downloadsText(h.downloads)}</span> downloads
          </>
        }
        error={add.error ?? plan.error}
        action={
          installed ? (
            <Installed />
          ) : (
            <ActionButton hint={"Add the newest version of " + h.name} locked={lock} busy={add.busy || plan.busy} onClick={start}>
              <Download className="size-5" /> {add.busy ? "Adding..." : "Add"}
            </ActionButton>
          )
        }
      >
        <span className="line-clamp-2 text-sm text-muted">{h.summary}</span>
      </StoreRow>
      <Confirm ask={ask} onClose={() => setAsk(null)} />
    </>
  );
}

function UpdateRow({ u, world, icon, lock, onChanged }: { u: PackUpdate; world: string; icon?: string; lock?: string; onChanged: () => void }) {
  const update = useRowAction(onChanged);
  return (
    <StoreRow
      icon={icon}
      title={u.name}
      href={projectUrl(u.slug)}
      small={
        <span className="tabular-nums">
          {u.current} → {u.latest}
        </span>
      }
      error={update.error}
      action={
        <ActionButton kind="main" hint="Update to the newest version" detail="A backup is made first. The new version is active after the next start." locked={lock} busy={update.busy} onClick={() => void update.run(() => api.post("/worlds/packs/update", { world, name: u.name }))}>
          {update.busy ? "Updating..." : "Update"}
        </ActionButton>
      }
    />
  );
}
