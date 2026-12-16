import type { Setting } from "@/data/gameSettings";
import { editSetting, rowOf, show, useWorldState, type WorldState } from "@/lib/worldSettings";
import { SettingList } from "./SettingList";
import { SettingRow } from "./SettingRow";
import { WorldSettingControl } from "./WorldSettingControl";

// values of their own instead of the picked world's (New world): where they are, how one changes, what is wrong with which
interface OwnValues {
  state: Pick<WorldState, "fields" | "edits">;
  onEdit: (id: string, value: string) => void;
  errors?: Record<string, string>;
}

export function WorldSettingList({ settings, errors, own }: { settings: Setting[]; errors?: Record<string, string>; own?: OwnValues }) {
  const picked = useWorldState();
  const state = own?.state ?? picked;
  const edit = own?.onEdit ?? editSetting;
  const row = (s: Setting) => {
    const r = rowOf(state, s.id);
    const parent = settings.find((p) => p.id === s.under);
    const lock = (parent && s.needsParent && rowOf(state, parent.id).value !== "true" ? `Turn on ${parent.label} first` : undefined) ?? r.lock;
    const id = "setting-" + s.id;
    const grouped = s.kind === "cards" || s.kind === "dropdown";
    const error = (own?.errors ?? errors)?.[s.id];
    return (
      <SettingRow id={s.id} label={s.label} controlId={grouped ? undefined : id} info={s.info} fit={s.kind === "switch" ? "inline" : "wide"} unsaved={r.unsaved && !own} waiting={r.waiting} live={show(s, r.live)} lock={lock} below={error && <p role="alert" className="text-sm font-bold text-blood">{error}</p>}>
        <WorldSettingControl setting={s} id={id} value={r.value} disabled={!!lock} onChange={(v) => edit(s.id, v)} />
      </SettingRow>
    );
  };
  return <SettingList items={settings} row={row} />;
}
