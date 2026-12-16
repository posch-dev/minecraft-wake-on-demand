import type { ReactNode } from "react";

export function Subject({ children }: { children: ReactNode }) {
  return <p className="mb-3 border border-line bg-ground px-3 py-2 font-bold [overflow-wrap:anywhere]">{children}</p>;
}
