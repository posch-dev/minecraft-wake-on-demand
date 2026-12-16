// the part of the screen the page may use: the visual viewport shrinks when the phone keyboard opens, iOS leaves the layout viewport alone; null while pinch-zoomed
export function appBox(vv: { height: number; offsetTop: number; scale: number }): { height: number; top: number } | null {
  return vv.scale > 1.01 ? null : { height: Math.round(vv.height), top: Math.max(0, Math.round(vv.offsetTop)) };
}

// keyboard: a field has focus and the screen got clearly lower than before; short: keyboard open and too low for the header and filters, the input line must win (a small phone in landscape needs its menu)
export function keyboardState(base: number, height: number, editing: boolean): { keyboard: boolean; short: boolean } {
  return { keyboard: editing && height < base - 100, short: editing && height < base - 100 && height < 320 };
}

const editable = () => !!document.activeElement?.matches("input:not([type=checkbox],[type=radio],[type=file],[type=color],[type=range]),textarea,[contenteditable=true]");

// keeps --app-h and --app-top on <html> in step with the visual viewport (CSS falls back to 100dvh and 0), and data-kb / data-short for layouts that give way
export function trackViewport(): void {
  const vv = window.visualViewport;
  if (!vv) return;
  const root = document.documentElement;
  let base = vv.height;
  const sync = () => {
    const box = appBox(vv);
    const editing = editable();
    if (!editing) base = vv.height;
    const s = keyboardState(base, vv.height, editing);
    root.toggleAttribute("data-kb", s.keyboard);
    root.toggleAttribute("data-short", s.short);
    if (box) {
      root.style.setProperty("--app-h", box.height + "px");
      root.style.setProperty("--app-top", box.top + "px");
    } else {
      root.style.removeProperty("--app-h");
      root.style.removeProperty("--app-top");
    }
  };
  vv.addEventListener("resize", sync);
  vv.addEventListener("scroll", sync);
  addEventListener("focusout", () => setTimeout(sync));
  addEventListener("focusin", () => setTimeout(sync));
  sync();
}
