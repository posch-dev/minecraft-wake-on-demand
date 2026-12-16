import { cn } from "@/lib/cn";

// filled bar, 0..1; the number goes next to it, not inside
export function Meter({ value, label, className }: { value: number; label: string; className?: string }) {
  const v = Math.min(Math.max(Number.isFinite(value) ? value : 0, 0), 1);
  return (
    <div role="meter" aria-label={label} aria-valuemin={0} aria-valuemax={100} aria-valuenow={Math.round(v * 100)} className={cn("edge h-4 bg-ground", className)}>
      <div className={cn("h-full", v > 0.9 ? "bg-blood" : v > 0.75 ? "bg-amber" : "bg-grass")} style={{ width: `${v * 100}%` }} />
    </div>
  );
}
