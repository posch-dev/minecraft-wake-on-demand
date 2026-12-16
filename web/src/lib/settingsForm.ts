import { useCallback, useEffect, useRef, useState } from "react";
import { useFlash } from "./useFlash";

import { api, ApiError } from "./api";
import { setLeaveGuard } from "./leaveGuard";

export interface Field {
  id: string;
  group: string;
  kind: "check" | "number" | "choice" | "text";
  label: string;
  value: string;
  min?: number;
  max?: number;
  options?: string[];
  note?: string;
  lock?: string;
  restart: boolean;
  under?: string;
  // saved, but not in use until the restart
  waiting?: boolean;
  // waiting: the value in use until then, missing = secret
  live?: string;
  secret?: boolean;
  // the world page: each world can have its own value
  perWorld?: boolean;
  game?: boolean;
  dropdown?: boolean;
  // client side: the text is a time window, this one is offered when there is none yet
  window?: string;
}

export interface SettingsPage {
  ready: boolean;
  note?: string;
  world: string;
  running: boolean;
  groups: { id: string; title: string; note?: string }[];
  fields: Field[];
}

export interface Check {
  changes: string[];
  warnings: string[];
  field_warnings: Record<string, string>;
  // lock reason per field with the edits in, missing = free
  locks: Record<string, string>;
  errors: Record<string, string>;
  restart: boolean;
  typed?: string;
  backup_note?: string;
  // a warning is about plugins and mods that will not load, the save needs accept_addons
  addons?: boolean;
}

// a check without risks or locks, for pages that know their changes themselves
export const plainCheck = (changes: string[], restart = false): Check => ({ changes, warnings: [], field_warnings: {}, locks: {}, errors: {}, restart });

export interface Staged {
  labels: string[];
  // null = done, else the error text
  commit: () => Promise<string | null>;
  drop: () => void;
}

const CHECK_DELAY_MS = 250;
const SAVED_MS = 3000;

const toMap = (fields: Field[]) => Object.fromEntries(fields.map((f) => [f.id, f.value]));
const NONE: Record<string, string> = {};

// a loaded page with the edits on it; from = the saved value each field was edited from
interface FormState {
  page: SettingsPage;
  values: Record<string, string>;
  from: Record<string, string>;
}

// puts a fresh page under the edits: what differs from its saved value, or from what was just sent, was typed and stays
export function withFresh(old: FormState | null, page: SettingsPage, sent: Record<string, string> = NONE): FormState {
  const now = toMap(page.fields);
  const from = { ...old?.from, ...sent };
  const typed = Object.entries(old?.values ?? NONE).filter(([id, v]) => id in now && v !== from[id]);
  return { page, values: { ...now, ...Object.fromEntries(typed) }, from: { ...now, ...Object.fromEntries(typed.map(([id]) => [id, from[id]])) } };
}

export interface Edits {
  values: Record<string, string>;
  loaded: Record<string, string>;
}

// a save that stopped on the way: what went through is the saved value now, the rest stays an edit
export function withSaved(old: FormState, sent: Record<string, string>, saved: string[]): FormState {
  const wrote = Object.fromEntries(saved.filter((id) => id in sent).map((id) => [id, sent[id]]));
  return withFresh(old, { ...old.page, fields: old.page.fields.map((f) => ({ ...f, value: wrote[f.id] ?? f.value })) }, wrote);
}

// what check and save get: only the edits
export function editsOf({ page, values, from }: FormState): Edits {
  const ids = page.fields.filter((f) => values[f.id] !== f.value).map((f) => f.id);
  const pick = (all: Record<string, string>) => Object.fromEntries(ids.map((id) => [id, all[id]]));
  return { values: pick(values), loaded: pick(from) };
}

// one settings page: loads ${base}, holds edited values next to the saved ones, asks ${base}/check after every edit (debounced), saves with ${base}/save
export function useSettingsForm(base: string, world?: string, staged?: Staged) {
  const [state, setState] = useState<FormState | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [checkState, setCheckState] = useState<Check | null>(null);
  const [saving, setSaving] = useState(false);
  const [notice, flash] = useFlash<string>(SAVED_MS);
  const checkSeq = useRef(0);
  const loadSeq = useRef(0);
  // a switch or a pick can lock other fields: ask at once, only typing waits
  const instant = useRef(false);

  const page = state?.page ?? null;
  const values = state?.values ?? NONE;
  const orig = page ? toMap(page.fields) : {};
  const edited = state ? Object.keys(editsOf(state).values) : [];
  const extra = staged?.labels ?? [];
  const dirty = edited.length > 0 || extra.length > 0;
  const check = dirty ? checkState : null;

  const reload = useCallback(
    (otherWorld = false) => {
      const seq = ++loadSeq.current;
      return api.get<SettingsPage>(base + (world ? "?world=" + encodeURIComponent(world) : "")).then(
        (next) => {
          // a slow older answer must not put old values back
          if (seq !== loadSeq.current) return;
          // another world: its edits do not belong here
          setState((old) => withFresh(otherWorld ? null : old, next));
          setCheckState(null);
          setLoadError(null);
        },
        (e: unknown) => setLoadError(e instanceof Error ? e.message : String(e)),
      );
    },
    [base, world],
  );

  useEffect(() => {
    void reload(true);
  }, [reload]);

  const askCheck = useCallback(
    async (edits: Edits) => {
      const seq = ++checkSeq.current;
      try {
        const res = await api.post<Check>(base + "/check", { ...edits, world });
        if (seq === checkSeq.current) setCheckState(res);
        return res;
      } catch {
        return null;
      }
    },
    [base, world],
  );

  useEffect(() => {
    if (!dirty || !state) return;
    const id = setTimeout(() => void askCheck(editsOf(state)), instant.current ? 0 : CHECK_DELAY_MS);
    return () => clearTimeout(id);
  }, [dirty, state, askCheck]);

  return {
    page,
    loadError,
    values,
    orig,
    dirty,
    edited,
    check,
    saving,
    notice: dirty ? null : notice,
    staged: extra,
    reload,
    set: (id: string, value: string) => {
      instant.current = !["text", "number"].includes(page?.fields.find((f) => f.id === id)?.kind ?? "text");
      setState((s) => s && { ...s, values: { ...s.values, [id]: value } });
    },
    cancel: () => {
      staged?.drop();
      setState((s) => s && withFresh(null, s.page));
    },
    // fresh answer for the dialogs + the edits it is about, null when the check failed
    freshCheck: async () => {
      if (!state) return null;
      const edits = editsOf(state);
      const check = await askCheck(edits);
      return check && { check: { ...check, changes: [...check.changes, ...extra] }, edits };
    },
    // saves the edits of a freshCheck, what was typed since stays unsaved; null = saved and reloaded, else the error text
    async save(edits: Edits, restart: boolean): Promise<string | null> {
      setSaving(true);
      try {
        const failed = await staged?.commit();
        if (failed) return failed;
        await api.post(base + "/save", { ...edits, restart, world, accept_addons: true });
        // counts as saved even if the reload fails, "Restart now" takes McWOD down
        setState((s) => s && withFresh(s, { ...s.page, fields: s.page.fields.map((f) => ({ ...f, value: edits.values[f.id] ?? f.value })) }, edits.values));
        await reload();
        flash("Saved.");
        return null;
      } catch (e) {
        if (e instanceof ApiError && e.saved.length > 0) setState((s) => s && withSaved(s, edits.values, e.saved));
        return e instanceof ApiError && e.message ? e.message : "Could not save.";
      } finally {
        setSaving(false);
      }
    },
  };
}

// while dirty, closing the tab and hash navigation ask first: ask(proceed) opens the dialog and calls proceed when the page may go
export function useLeaveGuard(dirty: boolean, ask: (proceed: () => void) => void) {
  const latest = useRef(ask);
  useEffect(() => {
    latest.current = ask;
  });
  useEffect(() => {
    if (!dirty) return;
    setLeaveGuard((proceed) => latest.current(proceed));
    return () => void setLeaveGuard(null);
  }, [dirty]);
  useEffect(() => {
    if (!dirty) return;
    const stop = (e: BeforeUnloadEvent) => e.preventDefault();
    addEventListener("beforeunload", stop);
    return () => removeEventListener("beforeunload", stop);
  }, [dirty]);
}
