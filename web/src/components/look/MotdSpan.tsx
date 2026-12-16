import { cn } from "@/lib/cn";
import type { MotdRun } from "@/lib/look";

export function MotdSpan({ run }: { run: MotdRun }) {
  const f = run.format;
  return (
    <span style={{ color: run.color || undefined }} className={cn(f.includes("l") && "font-bold", f.includes("o") && "italic", f.includes("n") && "underline", f.includes("m") && "line-through")}>
      {run.text}
    </span>
  );
}
