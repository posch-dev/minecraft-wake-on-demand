import { cn } from "@/lib/cn";
import { ranges, type Range } from "@/lib/trend";

export function RangeTabs({ value, onChange }: { value: Range; onChange: (r: Range) => void }) {
  return (
    <div role="group" aria-label="Time range" className="flex gap-1">
      {ranges.map((r) => (
        <button key={r.id} type="button" aria-pressed={value === r.id} onClick={() => onChange(r.id)} className={cn("edge min-h-11 flex-1 px-3 text-sm font-bold sm:flex-none", value === r.id ? "bg-grass text-on-solid" : "bg-raised hover:bg-line")}>
          {r.label}
        </button>
      ))}
    </div>
  );
}
