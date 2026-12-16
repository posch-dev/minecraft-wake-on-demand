import { useState } from "react";

import { cn } from "@/lib/cn";
import { initials, useWorldItems } from "@/lib/worldItems";

// the Minecraft item of a world, same size without the picture: initials or a plain symbol
export function WorldIcon({ name, item, className }: { name: string; item?: string; className?: string }) {
  const view = useWorldItems();
  const [broken, setBroken] = useState<string>();
  const box = cn("size-8 shrink-0", className);
  if (!view) return <span aria-hidden className={cn("inline-block", box)} />;
  const loaded = view.items.some((i) => i.id === item && i.texture);
  if (loaded && broken !== item) return <img src={"/api/worlds/items/" + item} alt="" onError={() => setBroken(item)} className={cn(box, "[image-rendering:pixelated]")} />;
  return (
    <svg viewBox="0 0 16 16" aria-hidden className={box}>
      <text x="8" y="8.5" textAnchor="middle" dominantBaseline="central" fontSize="10" fontWeight="700" fill="currentColor">
        {initials(name)}
      </text>
    </svg>
  );
}
