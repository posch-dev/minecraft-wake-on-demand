import type { ReactNode } from "react";

// fixed grey text at the end of a text input; the input needs pr-34 so typed text stays clear of it
export function Suffix({ text, children }: { text?: string; children: ReactNode }) {
  if (!text) return children;
  return (
    <div className="relative flex flex-col">
      {children}
      <span className="pointer-events-none absolute inset-y-0 right-3 flex items-center font-mono text-base text-muted">{text}</span>
    </div>
  );
}
