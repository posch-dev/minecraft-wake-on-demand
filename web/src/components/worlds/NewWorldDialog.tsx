import { Collapsible } from "@base-ui/react/collapsible";
import { ChevronDown, Pencil } from "lucide-react";
import { useEffect, useRef, useState } from "react";

import { SettingField } from "@/components/settings/SettingField";
import { WorldSettingList } from "@/components/settings/WorldSettingList";
import { ActionButton } from "@/components/ui/action-button";
import { Button } from "@/components/ui/button";
import { Modal } from "@/components/ui/modal";
import { TextField } from "@/components/ui/text-field";
import { WorldIcon } from "@/components/world/WorldIcon";
import { advanced, groups, type Setting } from "@/data/gameSettings";
import { api, ApiError } from "@/lib/api";
import { fieldOf, settingsOf } from "@/lib/newWorld";
import { folderName, freeName, validName } from "@/lib/worldName";
import type { Field, SettingsPage } from "@/lib/settingsForm";
import { useVersions, withVersions } from "@/lib/versions";
import { unlisted, useWorldState, visible, withEdit, type Edits } from "@/lib/worldSettings";
import type { WorldItemsView } from "@/lib/worldItems";
import { errorText, type World } from "@/lib/worlds";

import { WorldIconDialog } from "./WorldIconDialog";

const types = ["normal", "flat", "large biomes", "amplified", "single biome surface"];
const typeField: Field = {
  id: "level-type",
  group: "",
  kind: "choice",
  label: "World type",
  value: "normal",
  options: types,
  dropdown: true,
  note: "normal = usual terrain, flat = flat land",
  restart: false,
};
const structuresField: Field = {
  id: "structures",
  group: "",
  kind: "check",
  label: "Generate structures",
  value: "true",
  note: "villages, temples, strongholds",
  restart: false,
};
const hardcoreField: Field = {
  id: "hardcore",
  group: "",
  kind: "check",
  label: "Hardcore",
  value: "false",
  note: "one life, can not be changed later",
  restart: false,
};

const top = ["version", "type", "accepts-transfers", "difficulty", "gamemode"];
const everySetting = [...groups, advanced].flatMap((g) => g.settings);

// a new world: name, icon, seed, version, type and the game settings of that version, filled so that Create works at once; the server checks them and names the field
export function NewWorldDialog({ open, worlds, onClose, onDone }: { open: boolean; worlds: World[]; onClose: () => void; onDone: (name: string) => void }) {
  const played = useWorldState().fields;
  const [name, setName] = useState(() => freeName(worlds.map((w) => w.name)));
  const [item, setItem] = useState<string>();
  const [picking, setPicking] = useState(false);
  const [seed, setSeed] = useState("");
  const [type, setType] = useState("normal");
  const [structures, setStructures] = useState("true");
  const [hardcore, setHardcore] = useState("false");
  // version and type start as the played world has them
  const [edits, setEdits] = useState<Edits>(() => Object.fromEntries((["version", "type"] as const).flatMap((k) => (played?.[k] ? [[k, played[k].value]] : []))));
  const [fields, setFields] = useState<Record<string, Field>>({});
  const [more, setMore] = useState(false);
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [error, setError] = useState<string>();
  const [note, setNote] = useState<string>();
  const [busy, setBusy] = useState(false);
  const first = useRef<HTMLInputElement>(null);
  const version = edits.version;
  const versions = useVersions(edits.type ?? fields.type?.value);
  // the parent mounts it per opening, so the defaults are fresh; the item is a random free one
  useEffect(() => {
    let stale = false;
    api.get<WorldItemsView>("/worlds/items").then(
      (v) => !stale && setItem(v.suggest ?? undefined),
      () => {},
    );
    return () => {
      stale = true;
    };
  }, []);
  // the settings a version has; what it lacks is dropped, together with the edits of it
  useEffect(() => {
    let stale = false;
    const timer = setTimeout(() => {
      api.get<SettingsPage>("/worlds/new-fields" + (version ? "?version=" + encodeURIComponent(version) : "")).then(
        (page) => {
          if (stale) return;
          const next = Object.fromEntries(page.fields.filter((f) => !f.lock && f.id !== "hardcore").map((f) => [f.id, f]));
          setFields(next);
          setNote(page.note);
          setEdits((e) => Object.fromEntries(Object.entries(e).filter(([id]) => id.replace(/:on$/, "") in next || id in next)));
          setError(undefined);
        },
        (e) => !stale && setError(errorText(e, "Could not load the settings.")),
      );
    }, 300);
    return () => {
      stale = true;
      clearTimeout(timer);
    };
  }, [version]);
  const state = { fields, edits };
  const all: Setting[] = [...everySetting, ...unlisted(state)].map((s) => withVersions(s, versions, [version, fields.version?.value]));
  const create = async () => {
    setBusy(true);
    setError(undefined);
    setErrors({});
    try {
      await api.post("/worlds/new", {
        name,
        seed,
        type: type.replaceAll(" ", "_"),
        structures: structures === "true",
        hardcore: hardcore === "true",
        item,
        settings: settingsOf(fields, edits),
        version: edits.version ?? fields.version?.value,
        server_type: (edits.type ?? fields.type?.value)?.toUpperCase(),
      });
      onDone(name);
    } catch (e) {
      const id = e instanceof ApiError && e.field ? fieldOf(fields, e.field) : undefined;
      if (id && e instanceof Error) {
        setErrors({ [id]: e.message.replace(/^[\w-]+: /, "") });
        if (!top.includes(id)) setMore(true);
      } else setError(errorText(e));
    } finally {
      setBusy(false);
    }
  };
  const head = visible(state, top.map((id) => all.find((s) => s.id === id)!));
  const rest = visible(state, all.filter((s) => !top.includes(s.id)));
  const own = { state, errors, onEdit: (id: string, v: string) => setEdits((e) => withEdit({ fields, edits: e }, id, v).edits) };
  return (
    <Modal
      open={open}
      title="New world"
      onClose={onClose}
      initialFocus={first}
      className="w-[min(40rem,calc(100vw-2rem-var(--safe-l)-var(--safe-r)))]"
      actions={
        <>
          <Button kind="main" disabled={busy || !validName(name)} onClick={() => void create()}>
            Create
          </Button>
          <Button onClick={onClose}>Cancel</Button>
        </>
      }
    >
      <div className="flex flex-col gap-3 sm:[&_[data-control]:not(.shrink-0,:has([role=radiogroup]))]:w-72">
        <div className="flex items-start gap-2">
          <ActionButton hint="Change the icon" aria-label="Change the icon" className="mt-7 h-12 gap-1 px-1.5" onClick={() => setPicking(true)}>
            <WorldIcon name={name || "?"} item={item} />
            <Pencil aria-hidden className="size-3.5 text-muted" />
          </ActionButton>
          <div className="min-w-0 flex-1">
            <TextField ref={first} label="Name" hint="letters, digits, - and _ (shown as a space), up to 32" value={name} onChange={(e) => setName(folderName(e.target.value))} autoComplete="off" spellCheck={false} error={name !== "" && !validName(name) ? "Start with a letter or digit, then letters, digits, - and _, up to 32." : undefined} />
          </div>
        </div>
        <TextField label="Seed" hint="empty = random" value={seed} onChange={(e) => setSeed(e.target.value)} autoComplete="off" spellCheck={false} />
        <div className="divide-y divide-line">
          <WorldSettingList settings={head.slice(0, 1)} own={own} />
          {note && <p className="py-2 text-xs text-muted">{note}</p>}
          <WorldSettingList settings={head.slice(1)} own={own} />
          <SettingField field={hardcoreField} value={hardcore} locked={null} onChange={setHardcore} />
          <SettingField field={typeField} value={type} locked={null} onChange={setType} />
          <SettingField field={structuresField} value={structures} locked={null} onChange={setStructures} />
        </div>
        {rest.length > 0 && (
        <Collapsible.Root open={more} onOpenChange={setMore} render={<section className="edge" />}>
          <Collapsible.Trigger className="group flex w-full cursor-pointer items-center gap-3 p-3 hover:bg-raised">
            <h2 className="heading-pixel text-[0.7rem] text-muted">More settings</h2>
            <span className="ml-auto text-xs font-bold text-amber tabular-nums">{Object.keys(edits).filter((id) => id !== "version" && id !== "type").length > 0 && "changed"}</span>
            <ChevronDown className="size-5 text-muted group-data-panel-open:rotate-180" />
          </Collapsible.Trigger>
          <Collapsible.Panel className="px-3 pb-3">
            <WorldSettingList settings={rest} own={own} />
          </Collapsible.Panel>
        </Collapsible.Root>
        )}
        {error && (
          <p role="alert" className="text-sm font-bold text-blood">
            {error}
          </p>
        )}
      </div>
      <WorldIconDialog
        world={
          picking
            ? {
                name: name || "?",
                item,
                size_bytes: 0,
                modified: "",
                selected: false,
                is_new: true,
              }
            : null
        }
        worlds={worlds}
        onClose={() => setPicking(false)}
        onDone={() => setPicking(false)}
        onPick={(id) => (setItem(id), setPicking(false))}
      />
    </Modal>
  );
}
