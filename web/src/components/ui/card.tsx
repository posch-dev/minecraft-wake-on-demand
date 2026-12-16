import type { ReactNode } from "react";

import { cn } from "@/lib/cn";

export function Card({ title, children, className }: { title?: string; children: ReactNode; className?: string }) {
  return (
    <section className={cn("edge bg-panel p-4 sm:p-5", className)}>
      {title && <h2 className="heading-pixel mb-4 text-[0.7rem] text-muted">{title}</h2>}
      {children}
    </section>
  );
}
