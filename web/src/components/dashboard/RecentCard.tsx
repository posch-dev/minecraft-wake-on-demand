import { Card } from "@/components/ui/card";
import { Hint } from "@/components/ui/hint";
import { toneText, type Dashboard } from "@/lib/dashboard";
import { cn } from "@/lib/cn";
import { full, whenText } from "@/lib/format";

// latest McWOD events; the list scrolls inside the card
export function RecentCard({ view, now, className }: { view: Dashboard; now: number; className?: string }) {
  return (
    <Card title="Recent" className={className}>
      {view.recent.length === 0 ? (
        <p className="text-sm text-muted">Nothing yet</p>
      ) : (
        <ul className="-mx-2 flex flex-col lg:max-h-96 lg:overflow-y-auto">
          {view.recent.map((e, i) => (
            <li key={i}>
              <Hint short={e.text} detail={full(e.time)} className="flex min-h-11 items-center gap-3 px-2 py-1 hover:bg-line">
                <span className="w-24 shrink-0 whitespace-nowrap text-xs text-muted tabular-nums">{whenText(e.time, now)}</span>
                <span className={cn("min-w-0 flex-1 text-sm", toneText[e.tone])}>{e.text}</span>
              </Hint>
            </li>
          ))}
        </ul>
      )}
    </Card>
  );
}
