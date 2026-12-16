import { useCallback, useEffect, useId, useLayoutEffect, useSyncExternalStore } from "react";

let stack: string[] = [];
const subs = new Set<() => void>();
const set = (next: string[]) => ((stack = next), subs.forEach((f) => f()));
const instantIds = new Set<string>();
const subscribe = (f: () => void) => (subs.add(f), () => void subs.delete(f));

// every open popup registers here, only the newest one is shown and may close
export function usePopupStack(open: boolean) {
  const id = useId();
  const release = useCallback(() => (instantIds.delete(id), set(stack.filter((x) => x !== id))), [id]);
  useLayoutEffect(() => {
    if (open) {
      if (!stack.includes(id)) {
        if (stack.length > 0) instantIds.add(id);
        set([...stack, id]);
      }
      return;
    }
    // fallback: onOpenChangeComplete not firing must never leave the popup below hidden
    const t = setTimeout(() => release(), 400);
    return () => clearTimeout(t);
  }, [open, id, release]);
  useEffect(() => release, [release]);
  const top = useSyncExternalStore(subscribe, () => stack.at(-1));
  const covered = open && top !== undefined && top !== id && stack.includes(id);
  const idx = stack.indexOf(id);
  // the first render of an opening popup is not registered yet
  const instant = open ? idx > 0 || (idx < 0 && stack.length > 0) : instantIds.has(id);
  return { covered, instant, release, canClose: () => stack.at(-1) === id || !stack.includes(id) };
}

// classes of a popup or its backdrop that sits under a newer one, or that opens on another one (no fade)
export const COVERED = "data-covered:invisible data-covered:pointer-events-none data-instant:opacity-100! data-instant:transition-none";
