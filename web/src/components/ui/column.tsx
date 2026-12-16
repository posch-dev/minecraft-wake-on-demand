import type { ReactNode } from "react";

import { cn } from "@/lib/cn";

export function Column({ className, children }: { className?: string; children: ReactNode }) {
  return <div className={cn("mx-auto flex max-w-4xl flex-col gap-4 sm:gap-6", className)}>{children}</div>;
}
