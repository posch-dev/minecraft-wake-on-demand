import type { Dashboard } from "./dashboard";

export interface PaletteData {
  settings: { page: string; id: string; label: string; group: string; game?: boolean }[];
  actions: { id: string; label: string }[];
}

export interface PaletteItem {
  key: string;
  kind: "page" | "setting" | "action";
  label: string;
  hint: string;
  keywords: string[];
  page?: string;
  id?: string;
  locked?: string;
}

// cmdk filter: 0 hides; every word must be a substring of a name or keyword, then name equal > starts > word starts > rest, ties worlds and players > pages > settings > actions
export function score(value: string, search: string, keywords: string[] = []): number {
  const q = search.trim().toLowerCase();
  const words = q.split(/\s+/);
  const texts = keywords.map((k) => k.toLowerCase());
  if (q === "" || !words.every((w) => texts.some((t) => t.includes(w)))) return q === "" ? 1 : 0;
  const name = texts[0] ?? "";
  const rank = name === q ? 4 : name.startsWith(q) ? 3 : name.split(/[\s/-]+/).some((w) => w.startsWith(q)) ? 2 : 1;
  const tie = /^(world|player):/.test(value) ? 0.3 : value.startsWith("page:") ? 0.2 : value.startsWith("setting:") ? 0.1 : 0;
  return rank + tie;
}

// the buttons on top before typing: wake or sleep (whichever goes now), backup, invite
export function quickKeys(items: PaletteItem[]): string[] {
  const by = Object.fromEntries(items.map((i) => [i.key, i]));
  const power = !by["action:wake"]?.locked || !by["action:sleep"] ? "action:wake" : "action:sleep";
  return [power, "action:backup-now", "page:invite"].filter((k) => by[k]);
}

// jumps to a hash link; the page guard and the highlight listen to hashchange
export const goTo = (hash: string) => {
  location.hash = hash;
};

export const fieldHash = (page: string, id: string) => `#/${page}?field=${encodeURIComponent(id)}`;

export function paletteItems(data: PaletteData | null, view: Dashboard | null, pages: { id: string; label: string }[], now: number): PaletteItem[] {
  const label = Object.fromEntries(pages.map((p) => [p.id, p.label]));
  const holding = !!view?.status?.wake_suspended_until && Date.parse(view.status.wake_suspended_until) > now;
  const actions = (data?.actions ?? [])
    .filter((a) => (a.id !== "wake-resume" || holding) && (a.id !== "sleep" || view?.auto_sleep))
    .map((a) => ({ id: a.id, label: a.label }))
    .concat(holding ? [] : Object.entries(view?.hold_choices ?? {}).map(([name, minutes]) => ({ id: "wake-suspend/" + minutes, label: "Suspend wake for " + name })));
  return [
    ...pages.map((p): PaletteItem => ({ key: "page:" + p.id, kind: "page", label: p.label, hint: "Page", keywords: [], page: p.id })),
    ...actions.map((a): PaletteItem => ({ key: "action:" + a.id, kind: "action", label: a.label, hint: "Action", keywords: [], id: a.id, locked: view ? view.locked[a.id] : "waiting for the server state" })),
    ...(data?.settings ?? []).map((s): PaletteItem => {
      const page = s.id === "white-list" || s.id === "enforce-whitelist" ? "players" : s.game ? "game-settings" : s.page;
      return { key: "setting:" + page + ":" + s.id, kind: "setting", label: s.label, hint: s.group || label[page], keywords: [s.group, label[page]], page, id: s.id };
    }),
  ];
}
