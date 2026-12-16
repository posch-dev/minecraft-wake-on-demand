import { useSyncExternalStore } from "react";

import { api } from "./api";
import { onWorldItems } from "./live";

export interface WorldItem {
  id: string;
  label: string;
  group: string;
  family?: string;
  texture: boolean;
}

export interface WorldItemsView {
  items: WorldItem[];
  // a free item to start with, null = all taken
  suggest?: string | null;
}

let view: WorldItemsView | null = null;
let asked = false;
const subs = new Set<() => void>();

function load() {
  asked = true;
  api.get<WorldItemsView>("/worlds/items").then(
    (v) => {
      view = v;
      subs.forEach((f) => f());
    },
    () => {
      // initials until somebody looks again
      asked = false;
      view ??= { items: [] };
      subs.forEach((f) => f());
    },
  );
}

onWorldItems(load);

function subscribe(f: () => void) {
  subs.add(f);
  if (!asked) load();
  return () => void subs.delete(f);
}

// the items and which pictures are there, one store for every symbol on the page; null = not known yet
export const useWorldItems = () => useSyncExternalStore(subscribe, () => view);

// two letters for a world without a picture
export function initials(name: string) {
  const words = name.split(/[^A-Za-z0-9]+/).filter(Boolean);
  return (words.length > 1 ? words[0][0] + words[1][0] : (words[0] ?? "?").slice(0, 2)).toUpperCase();
}

export interface Tile {
  family?: string;
  items: WorldItem[];
}

// the picker's headings with their fields; a search shows its hits without families
export function pickerGroups(items: WorldItem[], search: string) {
  const words = search.toLowerCase().split(/\s+/).filter(Boolean);
  const groups = new Map<string, Tile[]>();
  for (const item of items) {
    const text = [item.label, item.family, item.group].join(" ").toLowerCase();
    if (!words.every((w) => text.includes(w))) continue;
    const tiles = groups.get(item.group) ?? groups.set(item.group, []).get(item.group)!;
    const family = words.length === 0 ? item.family : undefined;
    const same = family && tiles.find((t) => t.family === family);
    if (same) same.items.push(item);
    else tiles.push({ family, items: [item] });
  }
  return [...groups].map(([title, tiles]) => ({ title, tiles }));
}

const BEST = ["diamond", "netherite", "emerald", "golden", "iron"];

// the variant a closed family shows: the best material, else the first
export function bestVariant(items: WorldItem[]) {
  for (const m of BEST) {
    const hit = items.find((i) => i.id.startsWith(m + "_"));
    if (hit) return hit;
  }
  return items[0];
}
