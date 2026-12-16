import { useRef, type KeyboardEvent, type PointerEvent } from "react";

import { cn } from "@/lib/cn";
import { dayTime } from "@/lib/format";
import { minutesOf, pieces, timeOf } from "@/lib/timeWindow";

const STEP = 15;
const LAST = 1440 - STEP;
const keys: Record<string, number> = { ArrowLeft: -STEP, ArrowDown: -STEP, ArrowRight: STEP, ArrowUp: STEP, PageDown: -60, PageUp: 60 };
const hourFmt = new Intl.DateTimeFormat([], { hour: "numeric" });
const scale = [0, 6, 12, 18, 24].map((h) => hourFmt.format(new Date(2000, 0, 1, h)));

// the bar is half a handle longer than the day on both sides, the filling goes up to its rim
const rim = (percent: number) => (percent < 0.01 ? "-7px" : percent + "%");

type Edge = "from" | "to";

// one day as a bar with the window filled in; both ends drag or move with the arrow keys and may pass midnight, which a range slider can not
export function TimeBar({ label, from, to, disabled, taken, allowed, onChange }: { label: string; from: string; to: string; disabled?: boolean; taken?: { left: number; width: number }[]; allowed?: (from: string, to: string) => boolean; onChange: (from: string, to: string) => void }) {
  const track = useRef<HTMLDivElement>(null);
  const held = useRef<Edge | null>(null);
  const ends = { from, to };
  // an end at midnight sits on the right
  const spot = (e: Edge) => (e === "to" && to === "00:00" ? 1440 : minutesOf(ends[e]));

  const put = (e: Edge, minutes: number) => {
    // walk from where the end is towards the target and stop at the last allowed step
    let m = minutes;
    if (allowed) {
      const step = Math.sign(minutes - spot(e)) * STEP;
      const ok = (x: number) => allowed(...((e === "from" ? [timeOf(x), to] : [from, timeOf(x)]) as [string, string]));
      m = spot(e);
      while (step && m !== minutes && ok(m + step)) m += step;
    }
    const next = { ...ends, [e]: timeOf(m) };
    if (next[e] !== ends[e] && next.from !== next.to) onChange(next.from, next.to);
  };
  const at = (e: PointerEvent) => {
    const box = track.current!.getBoundingClientRect();
    const minutes = Math.round((((e.clientX - box.left) / box.width) * 1440) / STEP) * STEP;
    return Math.min(Math.max(minutes, 0), 1440);
  };
  const move = (e: PointerEvent) => {
    if (held.current) put(held.current, held.current === "from" ? Math.min(at(e), LAST) : at(e));
  };
  const grab = (e: PointerEvent) => {
    if (disabled || e.button !== 0) return;
    const m = at(e);
    held.current = Math.abs(m - spot("from")) <= Math.abs(m - spot("to")) ? "from" : "to";
    e.currentTarget.setPointerCapture(e.pointerId);
    track.current!.querySelector<HTMLElement>(`[data-edge=${held.current}]`)?.focus();
    e.preventDefault();
    move(e);
  };
  const release = () => (held.current = null);
  const key = (e: KeyboardEvent, edge: Edge) => {
    const by = keys[e.key];
    const other = ends[edge === "from" ? "to" : "from"];
    let next = e.key === "Home" ? 0 : e.key === "End" ? LAST : by && minutesOf(ends[edge]) + by;
    if (disabled || next === undefined) return;
    e.preventDefault();
    // an empty window is not allowed, step over it
    if (by && timeOf(next) === other) next += Math.sign(by) * STEP;
    put(edge, next);
  };

  const handle = (edge: Edge, name: string) => (
    <div
      role="slider"
      tabIndex={disabled ? -1 : 0}
      data-edge={edge}
      aria-label={`${label}: ${name}`}
      aria-valuemin={0}
      aria-valuemax={1439}
      aria-valuenow={minutesOf(ends[edge])}
      aria-valuetext={dayTime(ends[edge])}
      aria-disabled={disabled}
      onKeyDown={(e) => key(e, edge)}
      className="edge absolute top-1/2 h-9 w-5 -translate-x-1/2 -translate-y-1/2 bg-raised hover:bg-line focus-visible:z-10"
      style={{ left: (spot(edge) / 1440) * 100 + "%" }}
    />
  );
  return (
    <div className="px-2.5">
      <div onPointerDown={grab} onPointerMove={move} onPointerUp={release} onPointerCancel={release} className={cn("flex h-11 touch-none items-center select-none", disabled ? "cursor-not-allowed" : "cursor-pointer")}>
        <div ref={track} className="relative h-5 w-full">
          <div className="edge edge-pressed absolute inset-y-0 -inset-x-2.5 bg-ground" />
          {taken?.map((p) => (
            <div key={"t" + p.left} data-taken className="absolute inset-y-[3px] bg-muted/40" style={{ left: rim(p.left), right: rim(100 - p.left - p.width) }} />
          ))}
          {pieces(from, to).map((p) => (
            <div key={p.left} className="absolute inset-y-[3px] bg-(--on)" style={{ left: rim(p.left), right: rim(100 - p.left - p.width) }} />
          ))}
          {handle("from", "start")}
          {handle("to", "end")}
        </div>
      </div>
      <div aria-hidden className="relative h-4 text-xs text-muted tabular-nums">
        {scale.map((h, i) => (
          <span key={i} className={cn("absolute whitespace-nowrap", i === 0 ? "-left-2.5" : i === 4 ? "-right-2.5" : "-translate-x-1/2")} style={i > 0 && i < 4 ? { left: i * 25 + "%" } : undefined}>
            {h}
          </span>
        ))}
      </div>
    </div>
  );
}
