import { useRef, type ReactNode } from "react";

import { InfoIcon } from "@/components/ui/info";
import { cn } from "@/lib/cn";
import { useFieldFocus } from "@/lib/fieldFocus";
import { sentence } from "@/lib/format";

const size = { inline: "shrink-0", number: "w-full sm:w-56", wide: "w-full" };

export function SettingRow({ id, label, controlId, info, fit, nowrap, unsaved, waiting, live, lock, error, warning, below, children }: {
  id: string;
  label: string;
  controlId?: string;
  info?: string;
  fit: keyof typeof size;
  // the state text stays on one line
  nowrap?: boolean;
  unsaved?: boolean;
  waiting?: boolean;
  live?: string;
  lock?: string;
  // allowed range, when the value is out of it
  error?: string;
  warning?: string;
  below?: ReactNode;
  children: ReactNode;
}) {
  const row = useRef<HTMLDivElement>(null);
  const lit = useFieldFocus(id, row);
  const pending = unsaved || waiting;
  const state = () => {
    if (error) return `Allowed: ${error}`;
    if (lock) return sentence(lock);
    if (unsaved) return "Unsaved";
    if (!waiting) return null;
    return (
      <>
        Waiting for restart{live !== undefined && <span className="hidden [overflow-wrap:anywhere] sm:inline">, now {live || "empty"}</span>}
      </>
    );
  };
  return (
    <div ref={row} className={cn("flex flex-wrap items-center gap-x-3 py-2", pending && "[--off:var(--color-amber)] [--on:var(--color-amber)] [--value:var(--color-amber)]", lit && "bg-raised outline-3 outline-grass-hi")}>
      <div className="flex min-h-11 min-w-0 flex-1 flex-col justify-center sm:flex-row sm:items-center sm:justify-start sm:gap-3">
        <span className={cn("flex items-center text-sm font-bold", lock && "opacity-50")}>
          {controlId ? <label htmlFor={controlId}>{label}</label> : label}
          {info && <InfoIcon about={label} text={sentence(info)} />}
          {warning && <InfoIcon about={label} text={sentence(warning)} warn />}
        </span>
        {/* the phone keeps this line even when empty, so nothing jumps */}
        <span className="flex min-h-6 flex-1 flex-wrap items-center justify-between gap-x-2 text-xs sm:min-h-0">
          <span role={error ? "alert" : undefined} className={cn(nowrap ? "whitespace-nowrap" : "min-w-0", error ? "font-bold text-blood" : pending ? "font-bold text-amber" : "text-muted")}>
            {state()}
          </span>
        </span>
      </div>
      <div data-control className={cn(size[fit], lock && "opacity-50")}>{children}</div>
      {below && <div className="w-full pt-1 pb-2">{below}</div>}
    </div>
  );
}
