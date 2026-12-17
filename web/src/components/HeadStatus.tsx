import { WifiOff } from "lucide-react";

import { toneText } from "@/lib/dashboard";
import { cn } from "@/lib/cn";
import { headStatus, LOST } from "@/lib/headStatus";
import { useDashboard } from "@/lib/live";
import { useNow } from "@/lib/useNow";

const dot: Record<string, string> = { Good: "bg-grass-hi", Warn: "bg-amber", Bad: "bg-blood", Muted: "bg-muted", Normal: "bg-ink" };

// server state in the header on every page, live, a link to the dashboard; a lost stream replaces it
export function HeadStatus({ className }: { className?: string }) {
  const { view, live } = useDashboard();
  const now = useNow();
  const lost = !!view && !live;
  const s = headStatus(view, live, now);
  return (
    <div className={cn("flex min-w-0 items-center justify-center", className)}>
      {/* always there, so the screen reader hears the change */}
      <span role="status" className="sr-only">{lost ? LOST : ""}</span>
      {lost && (
        <span aria-hidden className="flex items-center gap-2 text-sm font-bold text-amber">
          <WifiOff className="size-4 shrink-0" /> {LOST}
        </span>
      )}
      {s && (
        <a href="#/dashboard" className={cn("flex h-9 items-center justify-center gap-2 px-2 text-sm font-bold whitespace-nowrap tabular-nums hover:bg-line sm:gap-3 lg:w-80", toneText[s.tone])}>
          <span className={cn("edge size-3 shrink-0", dot[s.tone], s.tone === "Warn" && "animate-pulse motion-reduce:animate-none")} />
          <span className="min-w-[4.5rem]">{s.word}</span>
          {s.parts.map((p) => (
            <span key={p} className="min-w-[3.5rem] font-normal text-ink sm:max-lg:hidden">{p}</span>
          ))}
        </a>
      )}
    </div>
  );
}
