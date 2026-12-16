import type { Say } from "@/lib/worlds";

// result of the last action: green, or red when it failed
export function Notice({ say }: { say: Say | null }) {
  if (!say) return null;
  return (
    <p role="status" className={say.ok ? "text-sm font-bold text-grass-hi" : "text-sm font-bold text-blood"}>
      {say.text}
    </p>
  );
}
