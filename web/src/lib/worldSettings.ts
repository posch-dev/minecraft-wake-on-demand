import { useEffect, useSyncExternalStore } from "react";

import { allSettings, type Setting } from "@/data/gameSettings";
import { api, ApiError } from "./api";
import type { Check, Field, SettingsPage } from "./settingsForm";
import { shownName } from "./worldName";
import { errorText, type WorldsView } from "./worlds";

export interface World {
  id: string;
  name: string;
  item?: string;
  playing?: boolean;
}

// who the Save button names; undefined with a single world, there is nobody to tell apart
export const saveTarget = (s: Pick<WorldState, "worlds" | "world">) => (s.worlds.length <= 1 ? undefined : shownName(s.world.name));

export type Edits = Record<string, string>;

export interface WorldState {
  worlds: World[];
  world: World;
  // the saved fields of that world, null while loading
  fields: Record<string, Field> | null;
  // why there are no fields
  error: string | null;
  edits: Edits;
}

interface RowState {
  value: string;
  unsaved: boolean;
  waiting: boolean;
  live: string;
  lock?: string;
}

type Form = Pick<WorldState, "fields" | "edits">;

export function rowOf(s: Form, id: string): RowState {
  const f = s.fields![id];
  const edit = s.edits[id];
  return {
    value: edit ?? f.value,
    unsaved: edit !== undefined,
    waiting: edit === undefined && !!f.waiting,
    live: f.live ?? f.value,
    lock: f.lock,
  };
}

// per-world fields the layout does not list, so none is lost; they land under Advanced
export function unlisted(s: Form): Setting[] {
  const known = new Set(allSettings.map((x) => x.id));
  return Object.values(s.fields ?? {})
    .filter((f) => f.game && !known.has(f.id))
    .map((f): Setting => ({
      id: f.id,
      label: f.label,
      kind: f.kind === "check" ? "switch" : f.kind === "number" ? "number" : f.kind === "choice" ? "dropdown" : "text",
      min: f.min,
      max: f.max,
      choices: f.options?.map((o) => ({ value: o, label: o })),
    }));
}

// the Game settings field an old #/server?field= link means (the id as it is or without the gameplay: prefix)
export const movedField = (fields: Field[] | undefined, asked: string | null) =>
  asked ? fields?.find((f) => f.game && (f.id === asked || f.id === "gameplay:" + asked)) : undefined;

export const visible = (s: Form, settings: Setting[]) => settings.filter((x) => s.fields?.[x.id]);

// one more edit; typing the saved value again takes it back
export function withEdit<S extends Form>(s: S, id: string, value: string): S {
  const f = s.fields![id];
  const rest = Object.fromEntries(Object.entries(s.edits).filter(([key]) => key !== id));
  return { ...s, edits: value === f.value ? rest : { ...rest, [id]: value } };
}

export function show(setting: Setting, value: string): string {
  if (setting.scale && value !== "" && !isNaN(Number(value))) value = String(Number(value) / setting.scale);
  if (setting.kind === "switch") return value === "true" ? "On" : "Off";
  return setting.choices?.find((c) => c.value === value)?.label ?? ((value || "empty") + (setting.unit ? " " + setting.unit : ""));
}

export const changesOf = (s: WorldState) =>
  [...allSettings, ...unlisted(s)]
    .filter((x) => x.id in s.edits && s.fields?.[x.id])
    .map((x) => {
      const row = rowOf(s, x.id);
      const before = rowOf({ ...s, edits: {} }, x.id).value;
      return `${x.label}: ${show(x, before)} -> ${show(x, row.value)}`;
    });

let state: WorldState = { worlds: [], world: { id: "", name: "" }, fields: null, error: null, edits: {} };
let started = false;
let seq = 0;
const subs = new Set<() => void>();

function set(next: WorldState) {
  state = next;
  subs.forEach((f) => f());
}

const subscribe = (f: () => void) => (subs.add(f), () => void subs.delete(f));

// with one world there is nothing to pick, the server then answers for it without a target
const target = (s: WorldState) => (s.worlds.length > 1 ? s.world.id : undefined);

async function loadFields(world: string | undefined) {
  const mine = ++seq;
  try {
    const page = await api.get<SettingsPage>("/server" + (world ? "?world=" + encodeURIComponent(world) : ""));
    if (mine === seq) set({ ...state, fields: page.ready ? Object.fromEntries(page.fields.map((f) => [f.id, f])) : null, error: page.ready ? null : (page.note ?? null) });
  } catch (e) {
    if (mine === seq) set({ ...state, fields: null, error: errorText(e, "Could not load.") });
  }
}

async function start() {
  if (started) return;
  started = true;
  try {
    const { worlds } = await api.get<WorldsView>("/worlds");
    const list = worlds.map((w) => ({ id: w.name, name: w.name, item: w.item, playing: w.selected }));
    set({ ...state, worlds: list, world: list.find((w) => w.playing) ?? list[0] ?? state.world });
    await loadFields(target(state));
  } catch (e) {
    started = false;
    set({ ...state, error: errorText(e, "Could not load.") });
  }
}

// the worlds, the picked one and its values, one store for the menu, the strip and the page; a reload starts over
export function useWorldState() {
  useEffect(() => void start(), []);
  return useSyncExternalStore(subscribe, () => state);
}

export function restartWorldState() {
  started = false;
  void start();
}

export function pickWorld(id: string) {
  const world = state.worlds.find((w) => w.id === id);
  if (!world) return;
  set({ ...state, world, fields: null, error: null, edits: {} });
  void loadFields(target(state));
}

export const editSetting = (id: string, value: string) => set(withEdit(state, id, value));
// reads the fields again, edits stay
export const reloadFields = () => loadFields(target(state));
export const dropEdits = () => set({ ...state, edits: {} });

const bodyOf = (edits: Edits) => ({ values: edits, loaded: Object.fromEntries(Object.keys(edits).map((id) => [id, state.fields?.[id]?.value ?? ""])), world: target(state) });

// what saving the edits would mean, throws when the server can not say
export const checkEdits = (edits: Edits) => api.post<Check>("/server/check", bodyOf(edits));

// writes the edits the dialog showed and reads the fields again, newer ones stay; acceptAddons = the dialog named the plugins and mods that break; null = saved, else the error text
export async function saveEdits(edits: Edits, restart: boolean, acceptAddons: boolean): Promise<string | null> {
  try {
    await api.post("/server/save", { ...bodyOf(edits), restart, accept_addons: acceptAddons });
    set({ ...state, edits: Object.fromEntries(Object.entries(state.edits).filter(([id, v]) => v !== edits[id])) });
    await loadFields(target(state));
    return null;
  } catch (e) {
    // what went through is saved, the rest stays an edit
    const saved = e instanceof ApiError ? e.saved : [];
    set({ ...state, edits: Object.fromEntries(Object.entries(state.edits).filter(([id]) => !saved.includes(id))) });
    await loadFields(target(state));
    return errorText(e, "Could not save.");
  }
}
