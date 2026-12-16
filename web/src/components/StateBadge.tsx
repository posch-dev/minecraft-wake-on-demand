import { Hint } from "@/components/ui/hint";
import { stateInfo, type ServerState } from "@/data/sample";
import { cn } from "@/lib/cn";

const look: Record<ServerState, { text: string; dot: string }> = {
  asleep: { text: "text-muted", dot: "bg-muted" },
  waking: { text: "text-amber", dot: "bg-amber animate-pulse motion-reduce:animate-none" },
  starting: { text: "text-amber", dot: "bg-amber animate-pulse motion-reduce:animate-none" },
  online: { text: "text-grass-hi", dot: "bg-grass-hi" },
  stopping: { text: "text-amber", dot: "bg-amber animate-pulse motion-reduce:animate-none" },
};

// the main thing on the dashboard: state word with a square dot, colour only for state
export function StateBadge({ state }: { state: ServerState }) {
  const { text, dot } = look[state];
  return (
    <Hint short={stateInfo[state].short} detail={stateInfo[state].detail} className="inline-flex">
      <span className={cn("heading-pixel flex items-center gap-3 text-xl sm:text-3xl", text)}>
        <span className={cn("edge size-5 shrink-0 sm:size-6", dot)} />
        {state}
      </span>
    </Hint>
  );
}
