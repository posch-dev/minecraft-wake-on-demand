import { useCallback, useEffect, useRef, useState } from "react";

import { api } from "./api";
import { errorText, type Hit } from "./worlds";

const PAGE = 20;

export type Sort = "relevance" | "downloads" | "newest" | "updated";

export const SORTS: { id: Sort; label: string }[] = [
  { id: "downloads", label: "Popular" },
  { id: "newest", label: "New" },
  { id: "updated", label: "Updated" },
  { id: "relevance", label: "Best match" },
];

// shortcut: fixed list of Modrinth's datapack categories, fetch /tag/category when they change often
export const CATEGORY_GROUPS: { title: string; items: string[] }[] = [
  { title: "Gameplay", items: ["adventure", "cursed", "game-mechanics", "magic", "minigame", "mobs"] },
  { title: "Content", items: ["decoration", "equipment", "food", "storage", "transportation", "worldgen"] },
  { title: "Server", items: ["economy", "management", "optimization", "social", "utility"] },
  { title: "Technical", items: ["library", "technology"] },
];

export const categoryLabel = (c: string) => c.charAt(0).toUpperCase() + c.slice(1).replace("-", " ");

// best match needs text to match against, so it falls back to popular without
export const effectiveSort = (sort: Sort, text: string): Sort => (sort === "relevance" && text.trim() === "" ? "downloads" : sort);

export const storeUrl = (text: string, sort: Sort, category: string | null, offset: number, path = "/worlds/modrinth") => {
  const p = new URLSearchParams({ q: text.trim(), sort: effectiveSort(sort, text), offset: String(offset) });
  if (category) p.set("category", category);
  return path + (path.includes("?") ? "&" : "?") + p;
};

export const projectUrl = (slug: string, addon = false) => "https://modrinth.com/" + (addon ? "project" : "datapack") + "/" + encodeURIComponent(slug);

export const downloadsText = (n: number) => new Intl.NumberFormat("en", { notation: "compact", maximumFractionDigits: 1 }).format(n);

// the value after it stopped changing for a moment
export function useDebounced<T>(value: T, ms = 300) {
  const [v, setV] = useState(value);
  useEffect(() => {
    const id = setTimeout(() => setV(value), ms);
    return () => clearTimeout(id);
  }, [value, ms]);
  return v;
}

// pages of hits: the first one for the filter, more() appends the next; a newer filter drops the answers of an older one
export function useStore(text: string, sort: Sort, category: string | null, path?: string) {
  const [state, setState] = useState<{ hits: Hit[]; done: boolean; loading: boolean; error?: string }>({ hits: [], done: false, loading: true });
  const ticket = useRef(0);
  const load = useCallback(
    async (base: Hit[]) => {
      const mine = ++ticket.current;
      setState({ hits: base, done: false, loading: true });
      try {
        const page = await api.get<Hit[]>(storeUrl(text, sort, category, base.length, path));
        // the same project can slide onto the next page while the list changes
        const fresh = page.filter((h) => !base.some((b) => b.slug === h.slug));
        if (mine === ticket.current) setState({ hits: [...base, ...fresh], done: page.length < PAGE, loading: false });
      } catch (e) {
        if (mine === ticket.current) setState({ hits: base, done: true, loading: false, error: errorText(e, "Could not reach Modrinth.") });
      }
    },
    [text, sort, category, path],
  );
  // a new filter starts over with its first page
  // eslint-disable-next-line react-hooks/set-state-in-effect
  useEffect(() => void load([]), [load]);
  const { hits } = state;
  return { ...state, more: () => void load(hits) };
}
