import { ArrowDown } from "lucide-react";
import { useLayoutEffect, useRef, useState, type ReactNode } from "react";

import { cn } from "@/lib/cn";

import { Button } from "./button";

const NEAR_PX = 24;

// scroll box that sticks to the bottom while you are there; scroll up and it stops, a button brings you back
export function FollowScroll({ count, children, className }: { count: number; children: ReactNode; className?: string }) {
  const box = useRef<HTMLDivElement>(null);
  const [following, setFollowing] = useState(true);
  useLayoutEffect(() => {
    if (following && box.current) box.current.scrollTop = box.current.scrollHeight;
  }, [count, following]);

  return (
    <div className={cn("relative", className)}>
      <div
        ref={box}
        onScroll={(e) => setFollowing(e.currentTarget.scrollHeight - e.currentTarget.scrollTop - e.currentTarget.clientHeight < NEAR_PX)}
        className="relative h-full overflow-y-auto overscroll-contain"
      >
        {children}
      </div>
      {!following && (
        <Button className="absolute right-4 bottom-3" onClick={() => setFollowing(true)}>
          <ArrowDown className="size-4" /> Follow
        </Button>
      )}
    </div>
  );
}
