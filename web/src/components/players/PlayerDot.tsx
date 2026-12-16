import { useState } from "react";

import { cn } from "@/lib/cn";

// the player's head from /api/heads; without uuid or on 404 the locator bar colour
export function PlayerDot({ uuid, color, offline, className }: { uuid?: string; color?: string; offline?: boolean; className?: string }) {
  const [failed, setFailed] = useState<string>();
  const box = cn("edge size-7 shrink-0 bg-line", offline && "grayscale", className);
  if (uuid && failed !== uuid) return <img alt="" aria-hidden src={"/api/heads/" + uuid} onError={() => setFailed(uuid)} className={cn(box, "[image-rendering:pixelated]")} />;
  return <span aria-hidden className={box} style={color && !offline ? { backgroundColor: color } : undefined} />;
}
