import { useEffect, useState, type RefObject } from "react";

const SHOW_MS = 2500;
// the query of a hash like #/page?a=b
export const hashParams = (hash = location.hash) => new URLSearchParams(hash.split("?")[1] ?? "");

export const wantedField = () => hashParams().get("field");

// true for a moment when the hash asks for this field (#/page?field=id): scrolls to it, focuses its control, then drops the query so the same link works again
export function useFieldFocus(id: string, row: RefObject<HTMLElement | null>): boolean {
  const [hit, setHit] = useState(false);
  useEffect(() => {
    let off: ReturnType<typeof setTimeout> | undefined;
    let watch: MutationObserver | undefined;
    const check = () => {
      if (wantedField() !== id) return;
      row.current?.scrollIntoView({ block: "center" });
      // not the info icon that can sit before the control
      const focusControl = () => row.current?.querySelector<HTMLElement>("[data-control] :is(button,input,select,textarea,[role=switch],[role=radio]):not([data-info],[aria-hidden=true],[tabindex='-1'])")?.focus({ preventScroll: true });
      focusControl();
      // a control that is swapped while the jump shows (version: text, then list) loses the focus with it
      watch?.disconnect();
      watch = new MutationObserver(() => document.activeElement === document.body && focusControl());
      if (row.current) watch.observe(row.current, { childList: true, subtree: true });
      setHit(true);
      clearTimeout(off);
      off = setTimeout(() => {
        watch?.disconnect();
        setHit(false);
        if (wantedField() === id) history.replaceState(null, "", location.hash.split("?")[0]);
      }, SHOW_MS);
    };
    // after the first paint, the page may still be laying out
    const first = requestAnimationFrame(check);
    addEventListener("hashchange", check);
    return () => {
      cancelAnimationFrame(first);
      clearTimeout(off);
      watch?.disconnect();
      removeEventListener("hashchange", check);
    };
  }, [id, row]);
  return hit;
}
