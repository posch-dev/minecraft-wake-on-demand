import type { Field, SettingsPage } from "./settingsForm";

export interface Layout {
  // often changed, in this order; the rest follows as the server sends it
  first?: string[];
  advanced?: string[];
  // group id to the title this page shows instead of the server's
  titles?: Record<string, string>;
}

export interface Section {
  id: string;
  title: string;
  note?: string;
  fields: Field[];
}

// the groups of a page as cards and the Advanced ones; a group without any field stays only for its note (why it is empty) when the server sent no field for it at all, all = what the server sent
export function arrange(groups: SettingsPage["groups"], fields: Field[], { first = [], advanced = [], titles = {} }: Layout, all: Field[] = fields): { cards: Section[]; advanced: Section[] } {
  const rank = (id: string) => (first.includes(id) ? first.indexOf(id) : first.length);
  const sorted = <T extends { id: string }>(list: T[]) => [...list].sort((a, b) => rank(a.id) - rank(b.id));
  const rare = (f: Field) => advanced.includes(f.id) || advanced.includes(f.group);
  const sections = (wanted: (f: Field) => boolean) => sorted(groups).map((g) => ({ ...g, title: titles[g.id] ?? g.title, fields: sorted(fields.filter((f) => f.group === g.id && wanted(f))) }));
  return {
    cards: sections((f) => !rare(f)).filter((s) => s.fields.length > 0 || (s.note && !all.some((f) => f.group === s.id))),
    advanced: sections(rare).filter((s) => s.fields.length > 0),
  };
}

// the one line of a card about the restart; names the fewer ones when only some wait for it
export function restartText(fields: Pick<Field, "label" | "restart">[], restartName = "server"): string | null {
  const waits = fields.filter((f) => f.restart);
  const rest = fields.filter((f) => !f.restart);
  if (waits.length === 0) return null;
  const text = restartName === "server" ? "Applies after restart" : `Applies after a ${restartName} restart`;
  const names = (list: typeof fields) => list.map((f) => f.label).join(", ");
  if (rest.length === 0) return text;
  return waits.length <= rest.length ? `${text}: ${names(waits)}` : `${text}, except ${names(rest)}`;
}
